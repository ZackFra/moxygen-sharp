using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Metadata loading and small rewrites for the runtime APIs added for corpus compatibility.
internal static class CorpusApiSupport
{
    public static string[] WithGenerated(string[] names) => names.Concat(GeneratedSchemaNames.All).Append("EntityParticle").Distinct().ToArray();

    public static string GeneratedSchemaSource()
    {
        var assembly = typeof(CorpusApiSupport).Assembly;
        var source = "";
        foreach (var file in new[] { "SecuritySchema", "GeneratedSchema", "../System/Wide6CCompat" })
        {
            var name = assembly.GetManifestResourceNames().FirstOrDefault(n => n.StartsWith("RtSrc.") && n.Replace('\\', '/') == "RtSrc.Schema/" + file || n.Replace('\\', '/') == "RtSrc." + file.Replace("../", ""));
            if (name == null) continue;
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name));
            source += "\n" + reader.ReadToEnd().Replace("AddGenerated(\"", "RegisterStandard(\"");
        }

        return source;
    }

    private static readonly (Regex Pattern, string Replacement)[] Rewrites =
    {
        (new Regex(@"(?<![\w\.])Component\s*\.\s*Apex\s*\.\s*(?=\w)", RegexOptions.IgnoreCase), "VisualforceComponents."),
        (new Regex(@"(?<![\w\.])DataSource\s*\.\s*(DeleteResult|UpsertResult)\s*\.\s*success(?=\s*\()", RegexOptions.IgnoreCase), "DataSource.$1.success_"),
        (new Regex(@"(?<![\w\.])Metadata\s*\.\s*Metadata\b", RegexOptions.IgnoreCase), "Metadata.MetadataComponent"),
        (new Regex(@"(?<![\w\.])schema\s*\.\s*fieldset\b", RegexOptions.IgnoreCase), "Schema.FieldSet"),
        (new Regex(@"(?<![\w\.])schema\s*\.\s*fieldsetmember\b", RegexOptions.IgnoreCase), "Schema.FieldSetMember"),
        (new Regex(@"(?<![\w\.])schema\s*\.\s*sobjectdescribeoptions\b", RegexOptions.IgnoreCase), "SObjectDescribeOptions"),
        (new Regex(@"\bVisualEditor\s*\.\s*DynamicPicklist\b", RegexOptions.IgnoreCase), "VisualEditor.DynamicPicklist"),
        (new Regex(@"\bVisualEditor\s*\.\s*DynamicPickListRows\b", RegexOptions.IgnoreCase), "VisualEditor.DynamicPickListRows"),
        (new Regex(@"\bInvocable\s*\.\s*Action\s*\.\s*Error\b", RegexOptions.IgnoreCase), "Invocable.Action.Error"),
        (new Regex(@"\bInvocable\s*\.\s*Action\s*\.\s*Result\b", RegexOptions.IgnoreCase), "Invocable.Action.Result"),
        (new Regex(@"(?<![\w\.])System\s*\.\s*(Finalizer|FinalizerContext|ParentJobResult)\b"), "global::Apex.System.$1"),
        (new Regex(@"\bCache\s*\.\s*(?:Org|Session)\s*\.\s*((?:Org|Session)CacheException)\b"), "Cache.$1"),
    };

    private static readonly Regex NamedSet = new(@"(?<=\.)fieldSets\s*\.\s*(?!getMap\b)(\w+)\b(?!\s*\()", RegexOptions.IgnoreCase);

    public static string Preprocess(string apex, string ns)
    {
        if (ns == "Moxygen" || apex == null) return apex;
        var relevant = Rewrites.Where(r => r.Pattern.IsMatch(apex)).ToList();
        var named = NamedSet.IsMatch(apex);
        if (relevant.Count == 0 && !named) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (var (pattern, replacement) in relevant)
        {
            foreach (Match m in pattern.Matches(masked))
            {
                var text = m.Result(replacement);
                if (text != m.Value) edits.Add((m.Index, m.Length, text));
            }
        }

        if (named)
        {
            foreach (Match m in NamedSet.Matches(masked)) edits.Add((m.Index, m.Length, "fieldSets.getMap().get('" + m.Groups[1].Value + "')"));
        }

        return SourceScanner.Apply(apex, edits);
    }

    public static string EmitFieldSets(IEnumerable<string> roots)
    {
        var calls = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories))
            .Select(Path.GetFullPath).Distinct().OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);
            var folder = new FileInfo(file).Directory;
            if (fileName.EndsWith(".fieldSet-meta.xml", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".fieldSet", StringComparison.OrdinalIgnoreCase))
            {
                if (folder?.Parent == null || !folder.Name.Equals("fieldSets", StringComparison.OrdinalIgnoreCase)) continue;
                var root = Load(file);
                if (root != null) Emit(calls, seen, folder.Parent.Name, root, fileName.Substring(0, fileName.IndexOf('.')));
            }
            else if (fileName.EndsWith(".object", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".object-meta.xml", StringComparison.OrdinalIgnoreCase))
            {
                if (!File.ReadAllText(file).Contains("<fieldSets>")) continue;
                var root = Load(file);
                if (root == null) continue;
                foreach (var set in root.Elements().Where(e => e.Name.LocalName == "fieldSets")) Emit(calls, seen, fileName.Substring(0, fileName.IndexOf('.')), set, null);
            }
        }

        if (calls.Length == 0) return null;
        return "using System.Runtime.CompilerServices;\nusing Apex.System;\n\ninternal static class MoxygenFieldSetRegistration\n{\n" +
            "    [ModuleInitializer]\n    internal static void Register()\n    {\n" + calls + "    }\n}\n";
    }

    private static XElement Load(string file)
    {
        try { return MetadataXml.Load(file).Root; }
        catch (System.Xml.XmlException) { return null; }
    }

    private static string Read(XElement e, string name) => e.Elements().FirstOrDefault(c => c.Name.LocalName == name)?.Value.Trim();

    private static void Emit(StringBuilder calls, HashSet<string> seen, string owner, XElement set, string fallback)
    {
        var name = Read(set, "fullName") is { Length: > 0 } full ? full : fallback;
        if (name == null || !seen.Add(owner + "." + name)) return;
        var fields = set.Elements().Where(e => e.Name.LocalName == "displayedFields" && !string.IsNullOrEmpty(Read(e, "field"))).ToList();
        var paths = string.Join(", ", fields.Select(f => Quote(Read(f, "field"))));
        var required = string.Join(", ", fields.Select(f => string.Equals(Read(f, "isRequired"), "true", StringComparison.OrdinalIgnoreCase) ? "true" : "false"));
        var owners = owner.Equals("Activity", StringComparison.OrdinalIgnoreCase) ? new[] { "Task", "Event" } : new[] { owner };
        foreach (var o in owners)
        {
            calls.AppendLine($"        FieldSetCatalog.Register({Quote(o)}, {Quote(name)}, {Quote(Read(set, "label"))}, {Quote(Read(set, "description"))}, new string[] {{ {paths} }}, new bool[] {{ {required} }});");
        }
    }

    private static string Quote(string value) =>
        value == null ? "null" : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
}
