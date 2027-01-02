using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Custom __Share objects and their sharing reasons.
public static partial class CustomObjectSupport
{
    private static readonly string[] StandardCauses = { "Manual", "Owner", "Rule", "ImplicitChild", "ImplicitParent", "Team", "TerritoryRule" };
    private static readonly Dictionary<string, List<string>> Causes = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Regex ShareUse = new(@"\b([A-Za-z][A-Za-z0-9_]*?)__share\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex CauseUse = new(@"\b([A-Za-z][A-Za-z0-9_]*?)__share\s*\.\s*RowCause\s*\.\s*(\w+__c)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    internal static bool IsShare(string name) => name.EndsWith("__Share", StringComparison.OrdinalIgnoreCase);

    internal static string ApexType(CustomField f) => MapType(ClrType(EffectiveType(f)));

    private static string MapType(string clr) => clr switch
    {
        "bool?" => "Boolean", "decimal?" => "Decimal", "string" => "String", _ => clr
    };

    internal static string RowCause(string share, string use)
    {
        IEnumerable<string> known = StandardCauses;
        if (Causes.TryGetValue(share, out var custom)) known = custom.Concat(StandardCauses);
        return known.FirstOrDefault(c => c.Equals(use, StringComparison.OrdinalIgnoreCase)) ?? use;
    }

    internal static List<CustomObject> AddShares(List<CustomObject> objects, IEnumerable<string> roots, IEnumerable<string> sources)
    {
        Causes.Clear();
        var labels = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        void Add(string stem, string cause, string label)
        {
            var name = stem + "__Share";
            if (!labels.TryGetValue(name, out var map)) labels[name] = map = new(StringComparer.OrdinalIgnoreCase);
            if (cause != null) map.TryAdd(cause, label ?? cause);
        }

        static string Read(XElement e, string n) => e.Elements().FirstOrDefault(c => c.Name.LocalName == n)?.Value.Trim();
        static XElement Load(string f) { try { return MetadataXml.Load(f).Root; } catch (System.Xml.XmlException) { return null; } }

        foreach (var file in roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories)).Distinct().OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var fileName = Path.GetFileName(file);
            var folder = new FileInfo(file).Directory;
            if (fileName.EndsWith(".sharingReason-meta.xml", StringComparison.OrdinalIgnoreCase) && folder?.Parent != null
                && folder.Name.Equals("sharingReasons", StringComparison.OrdinalIgnoreCase) && folder.Parent.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
            {
                var root = Load(file);
                if (root != null) Add(folder.Parent.Name[..^3], Read(root, "fullName") ?? fileName.Substring(0, fileName.IndexOf('.')), Read(root, "label"));
            }
            else if ((fileName.EndsWith("__c.object", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith("__c.object-meta.xml", StringComparison.OrdinalIgnoreCase))
                && File.ReadAllText(file).Contains("<sharingReasons>"))
            {
                var root = Load(file);
                var owner = fileName.Substring(0, fileName.IndexOf('.'));
                foreach (var r in root?.Elements().Where(e => e.Name.LocalName == "sharingReasons") ?? Enumerable.Empty<XElement>())
                    Add(owner[..^3], Read(r, "fullName"), Read(r, "label"));
            }
        }

        foreach (var shared in SharingRulesSupport.SharedCustomObjects(roots)) Add(shared[..^3], null, null);

        sources = sources.ToList();
        // Code that assembles share names at run time can reach any private or read-only custom object.
        if (sources.Any(s => s != null && Regex.IsMatch(s, @"'__share'", RegexOptions.IgnoreCase)))
            foreach (var file in roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateFiles(r, "*__c.object*", SearchOption.AllDirectories)).Distinct())
            {
                var fileName = Path.GetFileName(file);
                if (!Regex.IsMatch(fileName, @"__c\.object(-meta\.xml)?$", RegexOptions.IgnoreCase)) continue;
                var root = Load(file);
                if (root != null && Read(root, "sharingModel") is "Private" or "Read") Add(fileName.Substring(0, fileName.IndexOf('.'))[..^3], null, null);
            }

        foreach (var src in sources)
        {
            if (src == null || !src.Contains("__share", StringComparison.OrdinalIgnoreCase)) continue;
            var m = SourceScanner.Mask(src, false);
            foreach (Match u in ShareUse.Matches(m)) Add(u.Groups[1].Value, null, null);
            foreach (Match u in CauseUse.Matches(m)) Add(u.Groups[1].Value, u.Groups[2].Value, null);
        }

        foreach (var (key, map) in labels.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            var stem = key[..^7];
            var parent = objects.FirstOrDefault(o => o.Name.Equals(stem + "__c", StringComparison.OrdinalIgnoreCase));
            if (parent == null) objects.Add(parent = new CustomObject { Name = stem + "__c" });
            var share = new CustomObject { Name = parent.Name[..^3] + "__Share" };
            Causes[share.Name] = map.Keys.ToList();
            share.Fields.Add(new CustomField { Name = "ParentId", Type = "Lookup", ReferenceTo = parent.Name, RelationshipName = "Parent" });
            share.Fields.Add(new CustomField { Name = "UserOrGroupId", Type = "Lookup", ReferenceTo = "User,Group", RelationshipName = "UserOrGroup" });
            share.Fields.Add(new CustomField { Name = "AccessLevel", Type = "Picklist", PicklistValues = new[] { "Read", "Edit", "All" } });
            var causes = new[] { "Manual", "Owner", "Rule", "ImplicitChild" }.Concat(map.Keys).ToArray();
            share.Fields.Add(new CustomField
            {
                Name = "RowCause", Type = "Picklist", PicklistValues = causes, PicklistDefault = "Manual",
                PicklistLabels = causes.Select(c => map.TryGetValue(c, out var l) ? l : c).ToArray()
            });
            objects.Add(share);
        }

        return objects;
    }

    internal static string ShareMembers(CustomObject custom, IReadOnlyList<CustomObject> objects)
    {
        if (IsShare(custom.Name))
        {
            var parent = custom.Name[..^7] + "__c";
            return $"    public {parent} Parent {{ get => getSObject(\"Parent\") as {parent}; set => putSObject(\"Parent\", value); }}\n" +
                "    public SObject UserOrGroup { get => getSObject(\"UserOrGroup\"); set => putSObject(\"UserOrGroup\", value); }\n";
        }

        if (!custom.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) return "";
        var share = custom.Name[..^3] + "__Share";
        return objects.Any(o => o.Name.Equals(share, StringComparison.OrdinalIgnoreCase))
            ? $"    public List<{share}> Shares => CustomShareRuntime.Children<{share}>(this);\n" : "";
    }

    internal static string ShareRegistration(IReadOnlyList<CustomObject> objects) => HistoryRegistration(objects) +
        string.Concat(objects.Where(o => IsShare(o.Name)).Select(o => $"        CustomShareRuntime.Register(\"{o.Name}\", \"{o.Name[..^7]}__c\");\n"));
}

// Generates DataWeaveScriptResource classes for dw/*.dwl files.
internal static class DataWeaveSupport
{
    private static List<(string Name, string File)> scripts = new();

    public static IEnumerable<string> Names => scripts.Select(s => s.Name);

    public static void Begin(IEnumerable<string> roots, IEnumerable<string> sources)
    {
        scripts = new();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateFiles(r, "*.dwl", SearchOption.AllDirectories)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var n = Path.GetFileNameWithoutExtension(f);
            if (Regex.IsMatch(n, @"^[A-Za-z_]\w*$") && seen.Add(n)) scripts.Add((n, f));
        }

        foreach (var src in sources)
        {
            if (src == null || !src.Contains("DataWeaveScriptResource", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (Match m in Regex.Matches(SourceScanner.Mask(src, false), @"\bDataWeaveScriptResource\s*\.\s*(\w+)", RegexOptions.IgnoreCase))
                if (seen.Add(m.Groups[1].Value)) scripts.Add((m.Groups[1].Value, null));
        }
    }

    public static string Emit()
    {
        if (scripts.Count == 0) return null;
        var sb = new StringBuilder("public static class DataWeaveScriptResource\n{\n    [System.Runtime.CompilerServices.ModuleInitializer]\n    internal static void Register()\n    {\n");
        foreach (var (n, f) in scripts.Where(s => s.File != null))
            sb.Append($"        global::Apex.System.DataWeave.Register(\"{n}\", \"{File.ReadAllText(f).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t")}\");\n");
        sb.Append("    }\n");
        foreach (var (n, _) in scripts)
            sb.Append($"    public class @{n} : global::Apex.System.DataWeave.Script\n    {{\n        public @{n}() : base(\"{n}\") {{ }}\n    }}\n");
        return sb.Append("}\n").ToString();
    }
}

internal static partial class LanguageCompatSupport
{
    private static readonly Regex EnumCall2 = new(@"(?<![\w.])(FormulaEval\.FormulaGlobal|Auth\.(?:VerificationMethod|VerificationPolicy|SessionLevel)|ConnectApi\.(?:Credential\w+|NamedCredential\w*Type|CreateCredentialAction|ExternalCredentialParameterType))\s*\.\s*(values|valueOf)\s*\(");

    public static void PostprocessApi2(IEnumerable<TranspileResult> results, string ns)
    {
        if (!Enabled(ns)) return;
        foreach (var r in results.Where(r => r.Success))
        {
            var code = File.ReadAllText(r.OutputPath);
            var updated = code;
            if (updated.Contains("xception"))
                updated = Masked(updated, new Regex(@"(?<=\bcatch\s*\(\s*)\w*exception\b", RegexOptions.IgnoreCase), m => ExceptionNames.Value.TryGetValue(m.Value, out var n) ? n : m.Value);
            if (updated.Contains("getSObjectType"))
                updated = Masked(updated, new Regex(@"\(\s*new\s+(\w+)\s*\(\s*\)\s*\)\s*\.getSObjectType\s*\(\s*\)"), m => $"((SObject)new {m.Groups[1].Value}()).getSObjectType()");
            if (updated.Contains("Iterator<")) updated = BridgeIterators(updated);
            if (updated.Contains(".value"))
                updated = EnumCall2.Replace(updated, m => $"{Rt}ApexEnumMethods.{(m.Groups[2].Value == "values" ? "Values" : "ValueOf")}<{m.Groups[1].Value}>(");
            if (updated != code) File.WriteAllText(r.OutputPath, updated);
        }
    }

    private static readonly Lazy<Dictionary<string, string>> ExceptionNames = new(() =>
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in new Symbols().Types.Values)
            if (t.Qualified == t.Name && t.Name.EndsWith("Exception")) names.TryAdd(t.Name, t.Name);
        return names;
    });

    private static string Masked(string code, Regex rx, Func<Match, string> map)
    {
        if (!rx.IsMatch(code)) return code;
        var edits = new List<(int, int, string)>();
        foreach (Match m in rx.Matches(SourceScanner.Mask(code, true))) edits.Add((m.Index, m.Length, map(m)));
        return Apply(code, edits);
    }

    // Iterator<T> is a class in the runtime, so user implementations override it.
    private static string BridgeIterators(string code)
    {
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (var type in Scan(m, false).Where(t => t.Kind == "class"))
        {
            var colon = type.Header.IndexOf(':');
            if (colon < 0) continue;
            var bases = SourceScanner.SplitArgs(type.Header.Substring(colon + 1), true);
            var it = bases.FirstOrDefault(b => Regex.IsMatch(b, @"^(?:global::Apex\.System\.)?Iterator<"));
            if (it == null) continue;
            if (bases[0] != it)
            {
                bases.Remove(it);
                bases.Insert(0, it);
                var from = type.Open - type.Header.Length + colon + 1;
                edits.Add((from, type.Open - from, " " + string.Join(", ", bases) + " "));
            }

            foreach (var mem in type.Members.Where(x => x.IsMethod && x.Name is "hasNext" or "next" && !x.Has("static") && !x.Has("override")))
            {
                var v = Regex.Match(mem.Header, @"\b(virtual|new)\s+");
                if (v.Success) edits.Add((mem.Start + v.Index, v.Length, "override "));
                else edits.Add((mem.Start, 0, "override "));
            }
        }

        return Apply(code, edits);
    }
}
