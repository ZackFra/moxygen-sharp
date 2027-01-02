using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide14BCompat
{
    private const string Marker = "// moxygen-apex:";
    private static readonly Regex TypeCall = new(@"TriggerErrors\.Add\((?<type>@?[A-Za-z_]\w*(?:\.@?[A-Za-z_]\w*)*), ""(?<member>\w+)"", ", RegexOptions.Compiled);
    private static readonly Regex Declared = new(@"\b(?:class|interface|enum)\s+@?(\w+)", RegexOptions.Compiled);

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        var files = results.Where(r => r.Success && File.Exists(r.OutputPath) && File.Exists(r.SourcePath))
            .Select(r => (r.SourcePath, r.OutputPath, Code: File.ReadAllText(r.OutputPath))).ToList();
        HashSet<string> types = null;
        foreach (var (source, output, code) in files)
        {
            var updated = code;
            if (code.Contains("TriggerErrors.Add("))
            {
                types ??= files.SelectMany(f => Declared.Matches(f.Code).Select(m => m.Groups[1].Value)).ToHashSet();
                var masked = SourceScanner.Mask(code, true);
                // Holder.record.addError(...) where Holder is a class.
                updated = TypeCall.Replace(code, m =>
                {
                    var parts = m.Groups["type"].Value.Split('.').Select(p => p.TrimStart('@')).ToArray();
                    if (!parts.All(types.Contains)) return m.Value;
                    if (Regex.IsMatch(masked, @"[\w>\]]\s+@?" + parts[0] + @"\s*[=;,)]")) return m.Value;
                    return $"TriggerErrors.AddStatic({m.Groups["type"].Value}.{m.Groups["member"].Value}, ";
                });
            }
            if (!updated.Contains(Marker))
            {
                using var buffer = new MemoryStream();
                using (var zip = new GZipStream(buffer, CompressionLevel.Fastest, true))
                    zip.Write(Encoding.UTF8.GetBytes((source.EndsWith(".trigger", StringComparison.OrdinalIgnoreCase) ? "T" : "C") + File.ReadAllText(source)));
                updated = updated.TrimEnd() + "\n" + Marker + Convert.ToBase64String(buffer.ToArray()) + "\n";
            }
            if (updated != code) File.WriteAllText(output, updated);
        }
    }
}
