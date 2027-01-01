using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class TriggerSemanticsSupport
{
    private static readonly Regex FieldError = new(@"\.\s*(?<field>[A-Za-z_]\w*)\s*\.\s*addError\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] Operations = { "BEFORE_INSERT", "AFTER_INSERT", "BEFORE_UPDATE", "AFTER_UPDATE", "BEFORE_DELETE", "AFTER_DELETE", "AFTER_UNDELETE" };

    // switch on Trigger.operationType { when BEFORE_INSERT { ... } }
    private static string QualifyOperationLabels(string code)
    {
        if (!code.Contains("switch (") || code.IndexOf("operation", StringComparison.OrdinalIgnoreCase) < 0) return code;
        var masked = SourceScanner.Mask(code, true);
        var locals = Regex.Matches(masked, @"\bTriggerOperation\??\s+(@?\w+)").Select(m => m.Groups[1].Value).ToHashSet();
        var edits = new List<(int, int, string)>();
        foreach (Match m in Regex.Matches(masked, @"\bswitch \("))
        {
            var start = m.Index + m.Length;
            var close = SourceScanner.FindClose(masked, start - 1);
            if (close < 0) continue;
            var subject = masked.Substring(start, close - start).Trim();
            if (!locals.Contains(subject) && !Regex.IsMatch(subject, @"^(?:[\w.]+\.)?Trigger\s*\.\s*operationType$", RegexOptions.IgnoreCase)) continue;
            var open = SourceScanner.NextNonSpace(masked, close + 1);
            if (open >= masked.Length || masked[open] != '{') continue;
            var end = SourceScanner.FindClose(masked, open);
            for (var i = open + 1; i < end; i++)
            {
                var c = masked[i];
                if (c is '{' or '(' or '[')
                {
                    i = SourceScanner.FindClose(masked, i);
                    if (i < 0) break;
                    continue;
                }

                if (c == 's' && string.CompareOrdinal(masked, i, "switch (", 0, 8) == 0)
                {
                    var inner = masked.IndexOf('{', i);
                    i = inner < 0 ? -1 : SourceScanner.FindClose(masked, inner);
                    if (i < 0) break;
                    continue;
                }

                if (c != 'c' || char.IsLetterOrDigit(masked[i - 1]) || masked[i - 1] == '_') continue;
                var label = Regex.Match(masked.Substring(i, Math.Min(200, end - i)), @"^case\s+(?<label>(?:[\w]+\.)*(?<name>\w+))\s*:");
                if (!label.Success) continue;
                var op = Operations.FirstOrDefault(o => string.Equals(o, label.Groups["name"].Value, StringComparison.OrdinalIgnoreCase));
                if (op == null) continue;
                var group = label.Groups["label"];
                edits.Add((i + group.Index, group.Length, "Apex.System.TriggerOperation." + op));
                i += label.Length - 1;
            }
        }

        return SourceScanner.Apply(code, edits);
    }

    // Rewrites owner.member.addError(...) so the runtime can tell a field
    // error from an error on a record held by another object.
    public static string Postprocess(string code, string ns)
    {
        if (ns != "Moxygen" && code != null) code = QualifyOperationLabels(code);
        if (ns == "Moxygen" || code == null || code.IndexOf("addError", StringComparison.OrdinalIgnoreCase) < 0) return code;
        var masked = SourceScanner.Mask(code, true);
        foreach (var m in FieldError.Matches(masked).Reverse())
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var start = ReceiverStart(masked, m.Index);
            if (start < 0) continue;
            var receiver = code.Substring(start, m.Index - start);
            var args = code.Substring(open + 1, close - open - 1);
            code = code.Substring(0, start) + "Apex.System.TriggerErrors.Add(" + receiver + ", \"" + m.Groups["field"].Value + "\", " + args + ")" + code.Substring(close + 1);
            masked = SourceScanner.Mask(code, true);
        }

        return code;
    }

    private static int ReceiverStart(string text, int end)
    {
        var i = end;
        while (i > 0)
        {
            var c = text[i - 1];
            if (char.IsLetterOrDigit(c) || c is '_' or '.' or '@') { i--; continue; }
            if (c is ')' or ']')
            {
                var depth = 0;
                var j = i - 1;
                for (; j >= 0; j--)
                {
                    if (text[j] is ')' or ']') depth++;
                    else if (text[j] is '(' or '[' && --depth == 0) break;
                }

                if (j < 0) return -1;
                i = j;
                continue;
            }

            break;
        }

        return i == end ? -1 : i;
    }
}
