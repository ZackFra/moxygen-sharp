using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

internal static class Wide4ECompat
{
    // unpackagedMetadata is deployed alongside a package when its tests run.
    public static IEnumerable<string> UnpackagedPaths(JsonElement entry)
    {
        foreach (var key in new[] { "unpackagedMetadata", "seedMetadata" })
            if (entry.TryGetProperty(key, out var meta) && meta.ValueKind == JsonValueKind.Object
                && meta.TryGetProperty("path", out var p) && p.ValueKind == JsonValueKind.String)
                yield return p.GetString();
    }

    public static void EmitStandardValueSets(IEnumerable<string> dirs, StringBuilder calls)
    {
        foreach (var suffix in new[] { ".standardValueSet-meta.xml", ".standardValueSet" })
            foreach (var file in dirs.SelectMany(d => Directory.GetFiles(d, "*" + suffix, SearchOption.AllDirectories)).Distinct().OrderBy(f => f, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(file);
                if (!name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
                try { MetadataXml.Load(file); } catch (System.Xml.XmlException) { continue; }
                calls.AppendLine($"        StandardValueSets.Register({DescribeMetadataSupport.Literal(name[..^suffix.Length])}, {DescribeMetadataSupport.Literal(File.ReadAllText(file))});");
            }
    }

    private static readonly Regex DynamicCast = new(@"(?<=ApexCovariance\.Cast<(?:[^<>()]|<[^<>()]*>)*>\()(?=Trigger\.)", RegexOptions.Compiled);

    // Constructor initializers cannot dispatch dynamically, so Trigger collections are passed as object.
    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        foreach (var file in results.Where(r => r.Success).Select(r => r.OutputPath).Distinct())
        {
            if (!File.Exists(file)) continue;
            var code = File.ReadAllText(file);
            if (!code.Contains(">(Trigger.", StringComparison.Ordinal)) continue;
            var updated = DynamicCast.Replace(code, "(object)");
            if (updated != code) File.WriteAllText(file, updated);
        }
    }
}
