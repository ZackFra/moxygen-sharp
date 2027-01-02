using System.Xml;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Expands Metadata API files (*.object, *.md, *.labels) into a temporary source-format tree.
internal sealed class LegacyMetadataSupport : IDisposable
{
    private static readonly (string Element, string Folder, string Root, string Suffix)[] Children =
    {
        ("fields", "fields", "CustomField", ".field-meta.xml"),
        ("recordTypes", "recordTypes", "RecordType", ".recordType-meta.xml"),
        ("validationRules", "validationRules", "ValidationRule", ".validationRule-meta.xml"),
        ("listViews", "listViews", "ListView", ".listView-meta.xml"),
        ("fieldSets", "fieldSets", "FieldSet", ".fieldSet-meta.xml"),
    };

    private static readonly (string Folder, string From, string To)[] Copies =
    {
        ("customMetadata", ".md", ".md-meta.xml"),
        ("labels", ".labels", ".labels-meta.xml"),
        ("permissionsets", ".permissionset", ".permissionset-meta.xml"),
        ("customPermissions", ".customPermission", ".customPermission-meta.xml"),
        ("profiles", ".profile", ".profile-meta.xml"),
        ("queues", ".queue", ".queue-meta.xml"),
        ("permissionsetgroups", ".permissionsetgroup", ".permissionsetgroup-meta.xml"),
    };

    public string Root { get; private set; }

    public static LegacyMetadataSupport Expand(IEnumerable<string> roots)
    {
        var result = new LegacyMetadataSupport();
        var files = roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories))
            .Where(f => f.EndsWith(".object") || Copies.Any(c => f.EndsWith(c.From)))
            .Select(Path.GetFullPath).Distinct().OrderBy(f => f, StringComparer.Ordinal).ToList();
        foreach (var file in files)
        {
            var info = new FileInfo(file);
            var folder = info.Directory?.Name ?? "";
            var stem = Path.GetFileNameWithoutExtension(file);
            if (info.Extension == ".object")
            {
                if (!folder.Equals("objects", StringComparison.OrdinalIgnoreCase)) continue;
                var doc = Load(file);
                if (doc?.Root == null || doc.Root.Name.LocalName != "CustomObject") continue;
                var ns = doc.Root.Name.Namespace;
                var dir = result.Dir("objects", stem);
                foreach (var (element, sub, rootName, suffix) in Children)
                    foreach (var child in doc.Root.Elements(ns + element).ToList())
                    {
                        child.Remove();
                        var name = child.Element(ns + "fullName")?.Value;
                        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
                        child.Name = ns + rootName;
                        if (element == "fields") UpgradePicklist(child, ns);
                        new XDocument(child).Save(Path.Combine(result.Dir("objects", stem, sub), name + suffix));
                    }

                doc.Save(Path.Combine(dir, stem + ".object-meta.xml"));
                continue;
            }

            foreach (var (from, ext, to) in Copies)
                if (info.Extension == ext && folder.Equals(from, StringComparison.OrdinalIgnoreCase) && Load(file) != null)
                    File.Copy(file, Path.Combine(result.Dir(from), stem + to), true);
        }

        return result;
    }

    // Older metadata keeps picklist values under <picklist><picklistValues>.
    private static void UpgradePicklist(XElement field, XNamespace ns)
    {
        var old = field.Element(ns + "picklist");
        if (old == null || field.Element(ns + "valueSet") != null) return;
        var set = new XElement(ns + "valueSet", old.Elements(ns + "controllingField"));
        var def = new XElement(ns + "valueSetDefinition", old.Elements(ns + "sorted"));
        foreach (var v in old.Elements(ns + "picklistValues"))
        {
            var controls = v.Elements(ns + "controllingFieldValues").Select(c => c.Value).ToList();
            v.Elements(ns + "controllingFieldValues").Remove();
            v.Name = ns + "value";
            def.Add(new XElement(v));
            if (controls.Count > 0)
                set.Add(new XElement(ns + "valueSettings", controls.Select(c => new XElement(ns + "controllingFieldValue", c)), new XElement(ns + "valueName", v.Element(ns + "fullName")?.Value)));
        }

        set.Add(def);
        old.ReplaceWith(set);
    }

    private static XDocument Load(string file)
    {
        try { return MetadataXml.Load(file); }
        catch (XmlException) { return null; }
    }

    private string Dir(params string[] parts)
    {
        Root ??= Directory.CreateTempSubdirectory("moxygen-mdapi-").FullName;
        var dir = Path.Combine(new[] { Root }.Concat(parts).ToArray());
        Directory.CreateDirectory(dir);
        return dir;
    }

    public void Dispose()
    {
        try { if (Root != null) Directory.Delete(Root, true); }
        catch (IOException) { }
    }
}
