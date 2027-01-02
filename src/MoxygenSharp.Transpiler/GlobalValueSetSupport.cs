using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Resolves <valueSet><valueSetName> references to globalValueSets/*.globalValueSet-meta.xml.
internal static class GlobalValueSetSupport
{
    private static readonly string[] Suffixes = { ".globalValueSet-meta.xml", ".globalValueSet" };
    private static Dictionary<string, XElement[]> sets = new(StringComparer.OrdinalIgnoreCase);

    public static void Load(IEnumerable<string> roots)
    {
        var loaded = new Dictionary<string, XElement[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var suffix in Suffixes)
            {
                foreach (var file in Directory.GetFiles(root, "*" + suffix, SearchOption.AllDirectories))
                {
                    var fileName = Path.GetFileName(file);
                    if (!fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var element = MetadataXml.Load(file).Root;
                    if (element == null)
                    {
                        continue;
                    }

                    var ns = element.Name.Namespace;
                    IEnumerable<XElement> values = element.Elements(ns + "customValue");
                    if (string.Equals(element.Element(ns + "sorted")?.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase))
                    {
                        values = values.OrderBy(value => value.Element(ns + "label")?.Value ?? value.Element(ns + "fullName")?.Value ?? string.Empty, StringComparer.OrdinalIgnoreCase);
                    }

                    loaded.TryAdd(Normalize(fileName.Substring(0, fileName.Length - suffix.Length)), values.ToArray());
                }
            }
        }

        sets = loaded;
    }

    // Returns null when the field does not reference a known global value set.
    public static IEnumerable<XElement> Values(XElement field)
    {
        var name = Name(field?.Element(field.Name.Namespace + "valueSet"));
        return name != null && sets.TryGetValue(name, out var values) ? values : null;
    }

    // Picklists backed by a global value set are restricted by default.
    public static bool IsRestricted(XElement valueSet)
    {
        var name = Name(valueSet);
        return name != null && sets.ContainsKey(name) && valueSet.Element(valueSet.Name.Namespace + "restricted") == null;
    }

    private static string Name(XElement valueSet)
    {
        var name = valueSet?.Element(valueSet.Name.Namespace + "valueSetName")?.Value.Trim();
        return string.IsNullOrEmpty(name) ? null : Normalize(name);
    }

    private static string Normalize(string name) =>
        name.EndsWith("__gvs", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 5) : name;
}
