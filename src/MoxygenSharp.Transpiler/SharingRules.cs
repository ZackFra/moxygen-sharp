using System.Text;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Embeds sharing rules, and the public groups and roles they refer to.
internal static class SharingRulesSupport
{
    private static IEnumerable<(string Name, string File)> Files(IEnumerable<string> dirs, string kind)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var suffix in new[] { "." + kind + "-meta.xml", "." + kind })
            foreach (var file in dirs.Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*" + suffix, SearchOption.AllDirectories)).Distinct().OrderBy(f => f, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(file);
                if (!name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
                name = Uri.UnescapeDataString(name[..^suffix.Length]);
                if (seen.Add(name)) yield return (name, file);
            }
    }

    private static XElement Load(string file)
    {
        try { return MetadataXml.Load(file).Root; }
        catch (System.Xml.XmlException) { return null; }
    }

    private static IEnumerable<(string Name, XElement Root)> Rules(IEnumerable<string> dirs)
    {
        foreach (var (name, file) in Files(dirs, "sharingRules"))
        {
            var root = Load(file);
            var kept = root?.Elements().Where(e => e.Name.LocalName is "sharingCriteriaRules" or "sharingOwnerRules").ToArray();
            if (kept is { Length: > 0 }) yield return (name, new XElement(root.Name, kept));
        }
    }

    public static IEnumerable<string> SharedCustomObjects(IEnumerable<string> roots) =>
        Rules(roots).Select(r => r.Name).Where(n => n.EndsWith("__c", StringComparison.OrdinalIgnoreCase));

    public static void Emit(IEnumerable<string> dirs, StringBuilder calls)
    {
        var list = dirs.ToList();
        var any = false;
        void Call(string method, string name, XElement root) =>
            calls.AppendLine($"        SharingRuntime.{method}({DescribeMetadataSupport.Literal(name)}, {DescribeMetadataSupport.Literal(root.ToString(SaveOptions.DisableFormatting))});");
        foreach (var (name, root) in Rules(list)) { Call("RegisterRules", name, root); any = true; }
        if (!any) return;
        foreach (var (name, file) in Files(list, "group")) if (Load(file) is { } root) Call("RegisterPublicGroup", name, root);
        foreach (var (name, file) in Files(list, "role")) if (Load(file) is { } root) Call("RegisterRole", name, root);
    }
}
