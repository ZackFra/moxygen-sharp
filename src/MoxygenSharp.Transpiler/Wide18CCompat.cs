using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide18CCompat
{
    private static readonly Regex Version = new(@"<apiVersion>\s*([\d.]+)\s*</apiVersion>", RegexOptions.Compiled);

    // Fields added after API 62.0 appear when the project's newest class is new enough.
    private static readonly Regex Variable = new(@"@\s*InvocableVariable\s*\(((?:'(?:\\.|[^'\\])*'|[^)'])*)\)\s*(?:(?:public|global|private|protected|transient|final|webservice)\s+)*[\w.]+(?:\s*<[^;{}()]*>)?(?:\s*\[\s*\])?\s+(\w+)", RegexOptions.IgnoreCase);
    private static readonly Regex Required = new(@"\brequired\s*=\s*true\b", RegexOptions.IgnoreCase);
    private static readonly Regex ClassHead = new(@"\bclass\s+(\w+)", RegexOptions.IgnoreCase);

    private static void EmitNotes(IEnumerable<string> dirs, IEnumerable<string> sources, StringBuilder calls)
    {
        if (sources.Any(s => Regex.IsMatch(s, @"\bInvocable\s*\.\s*Action\b", RegexOptions.IgnoreCase)))
            foreach (var source in sources.Where(s => s.Contains("InvocableVariable", StringComparison.OrdinalIgnoreCase)))
            {
                var heads = ClassHead.Matches(source).ToArray();
                if (heads.Length == 0) continue;
                foreach (Match m in Variable.Matches(source))
                {
                    if (!Required.IsMatch(m.Groups[1].Value)) continue;
                    var owner = heads.LastOrDefault(h => h.Index < m.Index)?.Groups[1].Value ?? heads[0].Groups[1].Value;
                    var outer = heads[0].Groups[1].Value;
                    var path = (owner == outer ? outer : outer + "." + owner) + "." + m.Groups[2].Value;
                    calls.AppendLine($"        Wide18CFlow.Require({DescribeMetadataSupport.Literal(path)});");
                }
            }
        if (!sources.Any(s => Regex.IsMatch(s, @"\bMetadata\s*\.\s*Operations\b", RegexOptions.IgnoreCase))) return;
        foreach (var file in dirs.SelectMany(d => Directory.GetFiles(d, "*.md-meta.xml", SearchOption.AllDirectories)).Distinct())
        {
            var root = MetadataXml.Load(file).Root;
            if (root == null) continue;
            var ns = root.Name.Namespace;
            var text = root.Element(ns + "description")?.Value;
            var guarded = root.Element(ns + "protected")?.Value.Trim() == "true";
            if (string.IsNullOrEmpty(text) && !guarded) continue;
            var name = Path.GetFileName(file);
            calls.AppendLine($"        Metadata.RegisterNote({DescribeMetadataSupport.Literal(name[..^".md-meta.xml".Length])}, {DescribeMetadataSupport.Literal(text)}, {(guarded ? "true" : "false")});");
        }
    }

    public static void Emit(IEnumerable<string> dirs, IEnumerable<string> sources, StringBuilder calls)
    {
        EmitNotes(dirs, sources, calls);
        var newest = 0.0;
        foreach (var file in dirs.SelectMany(d => Directory.EnumerateFiles(d, "*.cls-meta.xml", SearchOption.AllDirectories)))
        {
            var m = Version.Match(File.ReadAllText(file));
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > newest) newest = v;
        }
        if (newest >= 65) calls.AppendLine($"        SchemaCatalog.ExposeGatedFields({(int)newest});");
    }
}
