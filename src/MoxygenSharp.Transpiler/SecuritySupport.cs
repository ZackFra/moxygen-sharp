using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Embeds permission set and profile metadata and rewrites user-mode DML statements.
public static class SecuritySupport
{
    private const string Marker = "moxygenUserModeDml";
    private static readonly Regex DmlMode = new(@"(?<=^|[;{}):]|\belse|\bdo)\s*(?<kw>insert|update|upsert|delete|undelete|merge)\s+as\s+(?<mode>user|system)\b\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex BareRunAs = new(@"(?<=^|[;{}):]|\belse|\bdo)\s*(?<kw>runAs)\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Marked = new(Marker + @"\s*\(\s*\)\s*;\s*Soql\.(insert|update|upsert|delete|undelete|merge)\(", RegexOptions.Compiled);

    public static string Preprocess(string apex, string ns)
    {
        if (apex == null) return apex;
        if (ns == "Moxygen")
        {
            if (apex.Contains("mockObjects = DataStore.getAllBySot(sot);"))
                return apex.Replace("mockObjects = DataStore.getAllBySot(sot);", "mockObjects = SharingRuntime.Filter(sot, DataStore.getAllBySot(sot));");

            // ObjectPermissions and FieldPermissions are often filtered by Parent.Profile.Name,
            // and permission sets that no profile owns have no Profile.
            return apex.Contains("class WhereLogicParentFieldStrategy")
                ? apex.Replace("parentRecord = DataStore.getById(parentRecord.Id);", "if (parentRecord.Id != null || !SecurityRuntime.IsPermissionObject(record)) parentRecord = DataStore.getById(parentRecord.Id);")
                : apex;
        }

        var dml = Regex.IsMatch(apex, @"\bas\s+(user|system)\b", RegexOptions.IgnoreCase);
        var runAs = apex.Contains("runas", StringComparison.OrdinalIgnoreCase);
        if (!dml && !runAs) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        if (runAs)
        {
            foreach (Match m in BareRunAs.Matches(masked)) edits.Add((m.Groups["kw"].Index, 5, "System.runAs"));
        }

        if (dml)
        {
            foreach (Match m in DmlMode.Matches(masked))
            {
                var kw = m.Groups["kw"];
                var verb = kw.Value.ToLowerInvariant();
                var system = m.Groups["mode"].Value.Equals("system", StringComparison.OrdinalIgnoreCase);
                var marked = system ? Wide7ACompat.SystemDml(verb) : "{ " + Marker + "(); " + verb + " ";
                if (marked == null)
                {
                    edits.Add((kw.Index, m.Index + m.Length - kw.Index, verb + " "));
                    continue;
                }

                var end = m.Index + m.Length;
                while (end < masked.Length && masked[end] != ';')
                {
                    if (masked[end] is '(' or '[' or '{')
                    {
                        end = SourceScanner.FindClose(masked, end);
                        if (end < 0) break;
                    }

                    end++;
                }

                if (end < 0 || end >= masked.Length)
                {
                    if (system) edits.Add((kw.Index, m.Index + m.Length - kw.Index, verb + " "));
                    continue;
                }
                edits.Add((kw.Index, m.Index + m.Length - kw.Index, marked));
                edits.Add((end + 1, 0, " }"));
            }
        }

        return SourceScanner.Apply(apex, edits);
    }

    public static string Postprocess(string code) =>
        code != null && code.Contains(Marker, StringComparison.Ordinal) ? Marked.Replace(code, "Soql.$1AsUser(") : code;

    public static string Emit(IEnumerable<string> roots)
    {
        var calls = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dirs = roots.Where(Directory.Exists).ToList();
        foreach (var (suffix, isProfile, element) in new[] { (".permissionset-meta.xml", false, "PermissionSet"), (".profile-meta.xml", true, "Profile") })
        {
            var files = dirs.SelectMany(d => Directory.GetFiles(d, "*" + suffix, SearchOption.AllDirectories))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                var fileName = Path.GetFileName(file);
                var name = fileName.Substring(0, fileName.Length - suffix.Length);
                name = Uri.UnescapeDataString(name);
                if (name.Length == 0 || !seen.Add(suffix + name)) continue;
                var root = MetadataXml.Load(file).Root;
                if (root == null || root.Name.LocalName != element) continue;
                // Keep only the elements the security runtime reads.
                root.Elements().Where(e => e.Name.LocalName is not ("label" or "description" or "objectPermissions" or "fieldPermissions" or "userPermissions" or "customPermissions" or "externalCredentialPrincipalAccesses" or "classAccesses" or "customMetadataTypeAccesses" or "customSettingAccesses") && !(isProfile && e.Name.LocalName is "custom" or "userLicense" && !root.Elements().Any(u => u.Name.LocalName == "userPermissions"))).Remove();
                calls.AppendLine($"        SecurityRuntime.Register({Quote(name)}, {(isProfile ? "true" : "false")}, {Quote(root.ToString(SaveOptions.DisableFormatting))});");
            }
        }

        foreach (var file in dirs.SelectMany(d => Directory.GetFiles(d, "*.customPermission-meta.xml", SearchOption.AllDirectories)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(file)[..^".customPermission-meta.xml".Length];
            if (name.Length == 0 || !seen.Add("custom:" + name)) continue;
            var root = MetadataXml.Load(file).Root;
            string Read(string element) => root?.Elements().FirstOrDefault(e => e.Name.LocalName == element)?.Value;
            calls.AppendLine($"        CustomPermissionRuntime.Declare({Quote(name)}, {Quote(Read("label") ?? name)}, {(Read("description") is { } text ? Quote(text) : "null")});");
        }

        foreach (var file in dirs.SelectMany(d => Directory.EnumerateFiles(d, "*.object*", SearchOption.AllDirectories)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var fileName = Path.GetFileName(file);
            if (!fileName.EndsWith(".object", StringComparison.OrdinalIgnoreCase) && !fileName.EndsWith(".object-meta.xml", StringComparison.OrdinalIgnoreCase)) continue;
            var text = File.ReadAllText(file);
            if (!text.Contains("sharingModel>")) continue;
            var name = fileName.Substring(0, fileName.IndexOf('.'));
            XElement root;
            try { root = XDocument.Parse(text).Root; }
            catch (System.Xml.XmlException) { continue; }
            var external = root?.Elements().FirstOrDefault(e => e.Name.LocalName == "externalSharingModel")?.Value.Trim();
            if (!string.IsNullOrEmpty(external) && seen.Add("external:" + name))
                calls.AppendLine($"        SharingRuntime.RegisterExternal({Quote(name)}, {Quote(external)});");
            var model = root?.Elements().FirstOrDefault(e => e.Name.LocalName == "sharingModel")?.Value.Trim();
            if (!string.IsNullOrEmpty(model) && seen.Add("sharing:" + name))
                calls.AppendLine($"        SharingRuntime.Register({Quote(name)}, {Quote(model)});");
        }

        if (calls.Length == 0) return null;
        return "using System.Runtime.CompilerServices;\nusing Apex.System;\n\n" +
            "internal static class MoxygenSecurityRegistration\n{\n" +
            "    [ModuleInitializer]\n    internal static void Register()\n    {\n" + calls + "    }\n}\n";
    }

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
}
