using System.Text;

namespace MoxygenSharp.Transpiler;

// Rewrites Apex multiline string literals (''' ... ''') as ordinary literals.
internal static class MultilineStringSupport
{
    private const string Quote = "'''";

    public static string Rewrite(string apex)
    {
        if (apex == null || !apex.Contains(Quote, StringComparison.Ordinal)) return apex;
        var sb = new StringBuilder(apex.Length);
        var i = 0;
        while (i < apex.Length)
        {
            if (string.CompareOrdinal(apex, i, Quote, 0, 3) == 0)
            {
                var open = i + 3;
                while (open < apex.Length && apex[open] is ' ' or '\t' or '\r') open++;
                if (open < apex.Length && apex[open] == '\n')
                {
                    var close = open + 1;
                    while (close < apex.Length && string.CompareOrdinal(apex, close, Quote, 0, 3) != 0) close += apex[close] == '\\' ? 2 : 1;
                    if (close < apex.Length)
                    {
                        var body = apex.Substring(open + 1, close - open - 1);
                        sb.Append('\'').Append(Convert(body)).Append('\'');
                        // Keep line numbers stable.
                        sb.Append('\n', body.Count(c => c == '\n') + 1);
                        i = close + 3;
                        continue;
                    }
                }
            }
            var end = SourceScanner.SkipTrivia(apex, i, false);
            if (end == i) end = i + 1;
            sb.Append(apex, i, end - i);
            i = end;
        }
        return sb.ToString();
    }

    private static string Convert(string body)
    {
        var lines = body.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var indent = int.MaxValue;
        for (var n = 0; n < lines.Length; n++)
        {
            var lead = lines[n].Length - lines[n].TrimStart().Length;
            if (lead == lines[n].Length && n < lines.Length - 1) continue;
            indent = Math.Min(indent, lead);
        }
        var sb = new StringBuilder();
        for (var n = 0; n < lines.Length; n++)
        {
            var line = lines[n].Trim().Length == 0 ? "" : lines[n].Substring(indent).TrimEnd();
            var joined = false;
            for (var k = 0; k < line.Length; k++)
            {
                var c = line[k];
                if (c == '\\')
                {
                    if (k + 1 == line.Length) { joined = true; break; }
                    sb.Append(c).Append(line[++k]);
                }
                else if (c == '\'') sb.Append("\\'");
                else sb.Append(c);
            }
            if (!joined && n < lines.Length - 1) sb.Append("\\n");
        }
        return sb.ToString();
    }
}
