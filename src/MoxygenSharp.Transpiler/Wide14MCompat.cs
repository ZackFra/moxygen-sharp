using System.Globalization;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Before API 45.0, Datetime.format() and Datetime.parse() use the JDK locale format without a comma.
internal static class Wide14MCompat
{
    public const string Marker = "// moxygen: jdk locale format";
    private static readonly Regex Version = new(@"<apiVersion>\s*([\d.]+)\s*</apiVersion>", RegexOptions.Compiled);

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        foreach (var r in results)
        {
            if (!r.Success || r.SourcePath == null || r.OutputPath == null) continue;
            var meta = r.SourcePath + "-meta.xml";
            if (!File.Exists(meta) || !File.Exists(r.OutputPath)) continue;
            var m = Version.Match(File.ReadAllText(meta));
            if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || v >= 45) continue;
            var code = File.ReadAllText(r.OutputPath);
            if (code.Contains("format") || code.Contains("parse")) File.WriteAllText(r.OutputPath, code + "\n" + Marker + "\n");
        }
    }
}
