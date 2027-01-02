using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

internal static class Wide23DSupport
{
    private static string Child(XElement e, string name) => e.Elements().FirstOrDefault(c => c.Name.LocalName == name)?.Value.Trim();

    // Only partitions that declare every capacity as zero are disabled.
    internal static string DisabledCache(XElement root, string name)
    {
        var calls = new StringBuilder();
        foreach (var type in root.Elements().Where(e => e.Name.LocalName == "platformCachePartitionTypes"))
        {
            var kind = Child(type, "cacheType");
            if (kind is not ("Session" or "Organization")) continue;
            var sizes = type.Elements().Where(e => e.Name.LocalName.StartsWith("allocated", StringComparison.Ordinal)).Select(e => e.Value.Trim()).ToList();
            if (sizes.Count > 0 && sizes.All(s => s == "0")) calls.AppendLine($"        Cache.DisablePartition(\"local.{name}\", \"{kind}\");");
        }
        return calls.ToString();
    }

    internal static string RefusedResource(string file, string name, string ext)
    {
        string type = null;
        var meta = Path.Combine(Path.GetDirectoryName(file), name + ".resource-meta.xml");
        if (File.Exists(meta))
        {
            try { type = Child(MetadataXml.Load(meta).Root, "contentType"); }
            catch (global::System.Xml.XmlException) { }
        }
        type ??= ext switch { ".json" => "application/json", ".xml" => "application/xml", _ => null };
        if (type == null || !Regex.IsMatch(name, @"^\w+$") || !Regex.IsMatch(type, @"^[\w.+/-]+$")) return "";
        return $"        StaticDataLoader.Wide23DRegisterContentType(\"{name}\", \"{type}\");\n";
    }

    internal static string LabelLanguages(IEnumerable<KeyValuePair<string, string>> languages) =>
        string.Concat(languages.OrderBy(l => l.Key, StringComparer.Ordinal).Select(l =>
            $"        Wide5ALabels.Wide23DRegisterLanguage({DescribeMetadataSupport.Literal(l.Key)}, {DescribeMetadataSupport.Literal(l.Value)});\n"));

    private static readonly Regex LabelUse = new(@"(?<=(?<![\w])Label\s*\.\s*(?:c\s*\.\s*)?)([A-Za-z_]\w*)\b(?!\s*[(.])", RegexOptions.Compiled);

    // Apex reads custom labels regardless of case.
    internal static void RecaseLabels(string generated, IEnumerable<string> files)
    {
        if (generated == null) return;
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in Regex.Matches(generated, @"^    public static string (\w+) =>", RegexOptions.Multiline)) names[m.Groups[1].Value] = m.Groups[1].Value;
        foreach (var file in files)
        {
            var code = File.ReadAllText(file);
            if (!code.Contains("Label")) continue;
            var fixedCode = LabelUse.Replace(code, m => names.TryGetValue(m.Value, out var n) ? n : m.Value);
            if (fixedCode != code) File.WriteAllText(file, fixedCode);
        }
    }
}
