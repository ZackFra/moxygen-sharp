using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static partial class DataCompatSupport
{
    private static readonly Regex MaybeDeclared = new(@"(?<=[\w>?\]),]\s*)(?<![\w.])@?([A-Za-z_]\w*)\s*(?=[=;,):]|\bin\b)", RegexOptions.Compiled);

    // Tells the runtime which names the enclosing member may declare, so that only
    // binds naming nothing at all are rejected up front.
    private static void NoteDeclared(StringBuilder extra, string fn, string owner, string masked, int at)
    {
        if (fn is not ("dynamicQuery" or "dynamicCount") || owner == "null") return;
        var braces = EnclosingBraces(masked, at);
        var classIndex = braces.FindIndex(b => TypeDecl.IsMatch(Header(masked, b).Text));
        if (classIndex < 1) return;
        var body = braces[classIndex - 1];
        var end = SourceScanner.FindClose(masked, body);
        if (end < 0) return;
        var start = Header(masked, body).Start;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in MaybeDeclared.Matches(masked.Substring(start, end - start))) names.Add(m.Groups[1].Value);
        extra.Append(", \"#declared\", (object)\"").Append(string.Join(",", names)).Append('"');
    }
}

internal static class Wide18BCompat
{
    [ThreadStatic] private static List<string> absent;
    private static readonly Regex Relation = new(@"\b([A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)*)__[rc]\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Custom relationships that only string literals in tests mention do not exist in a project with its own metadata.
    public static void FindAbsent(int declared, IEnumerable<string> sources)
    {
        absent = null;
        if (declared == 0) return;
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var text in sources)
        {
            if (text == null || !text.Contains("__", StringComparison.Ordinal)) continue;
            var mask = SourceScanner.Mask(text, false);
            var head = mask.IndexOf("class", StringComparison.OrdinalIgnoreCase);
            var test = head >= 0 && Regex.IsMatch(mask.Substring(0, head), @"@\s*istest\b", RegexOptions.IgnoreCase);
            foreach (Match m in Relation.Matches(text))
            {
                var stem = m.Groups[1].Value;
                if (!test || mask[m.Index] != '\u0001') used.Add(stem);
                else if (char.ToLowerInvariant(m.Value[^1]) == 'r') candidates.Add(stem);
            }
        }
        candidates.ExceptWith(used);
        if (candidates.Count > 0) absent = candidates.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static void Emit(StringBuilder calls, Func<string, string> quote)
    {
        if (absent != null) calls.AppendLine($"        Wide18BSchema.MarkAbsent({quote(string.Join(",", absent))});");
        absent = null;
    }
}
