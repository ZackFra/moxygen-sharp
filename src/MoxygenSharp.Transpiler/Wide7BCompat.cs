using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

internal static class Wide7BCompat
{
    // The engine resolves object names, which a same-named Apex class must not shadow.
    public static string PatchEngine(string apex) =>
        apex.Contains("Type.forName(") && Regex.IsMatch(apex, @"class (SchemaService|MockUpdateHandler|QueriedFieldResolver|ComparableService)\b")
            ? apex.Replace("Type.forName(", "Wide7BCompat.RecordType(") : apex;

    [ThreadStatic] private static List<string> phantoms;

    // A project that ships its object metadata has no objects that only appear inside string literals of its tests.
    public static void FindPhantoms(HashSet<string> declared, IEnumerable<string> all, IEnumerable<string> sources)
    {
        phantoms = new List<string>();
        Wide18BCompat.FindAbsent(declared.Count, sources);
        var candidates = all.Where(n => !declared.Contains(n) && (declared.Count > 0 || Wide9BCompat.AnnouncesAbsence(n)) && n.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && n.IndexOf("__", StringComparison.Ordinal) == n.Length - 3).ToList();
        if (candidates.Count == 0) return;
        var texts = sources.Where(s => s != null).ToList();
        var masks = new Dictionary<string, string>();
        foreach (var name in candidates)
        {
            var word = new Regex(@"\b" + Regex.Escape(name) + @"\b", RegexOptions.IgnoreCase);
            var phantom = true;
            foreach (var text in texts)
            {
                if (!word.IsMatch(text)) continue;
                if (!masks.TryGetValue(text, out var mask)) masks[text] = mask = SourceScanner.Mask(text, false);
                var head = mask.IndexOf("class", StringComparison.OrdinalIgnoreCase);
                if (head < 0 || !Regex.IsMatch(mask.Substring(0, head), @"@\s*istest\b", RegexOptions.IgnoreCase) || word.IsMatch(mask)) { phantom = false; break; }
            }
            if (phantom) phantoms.Add(name);
        }
    }

    // Embeds lookup filters declared in field metadata.
    public static void CollectLookupFilters(StringBuilder calls, IEnumerable<string> roots, Func<string, string> quote)
    {
        foreach (var name in phantoms ?? new List<string>()) calls.AppendLine($"        Wide7BCompat.MarkPhantom({quote(name)});");
        phantoms = null;
        Wide18BCompat.Emit(calls, quote);
        var files = roots.SelectMany(root => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            .Where(f => f.EndsWith(".field-meta.xml", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".object", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!File.ReadAllText(file).Contains("<lookupFilter>")) continue;
            XElement root;
            try { root = MetadataXml.Load(file).Root; }
            catch (System.Xml.XmlException) { continue; }
            if (root == null) continue;
            var ns = root.Name.Namespace;
            var info = new FileInfo(file);
            if (root.Name.LocalName == "CustomField")
            {
                if (info.Directory?.Parent is not { } owner || !info.Directory.Name.Equals("fields", StringComparison.OrdinalIgnoreCase)) continue;
                Add(calls, quote, owner.Name, root.Element(ns + "fullName")?.Value.Trim() ?? info.Name[..^".field-meta.xml".Length], root);
            }
            else
            {
                foreach (var field in root.Elements(ns + "fields"))
                    Add(calls, quote, info.Name[..^".object".Length], field.Element(ns + "fullName")?.Value.Trim(), field);
            }
        }
    }

    private static void Add(StringBuilder calls, Func<string, string> quote, string owner, string name, XElement field)
    {
        var filter = field.Element(field.Name.Namespace + "lookupFilter");
        if (filter == null || string.IsNullOrEmpty(name)) return;
        calls.AppendLine($"        Wide7BCompat.RegisterLookupFilter({quote(owner)}, {quote(name)}, {quote(filter.ToString(SaveOptions.DisableFormatting))});");
    }
}
