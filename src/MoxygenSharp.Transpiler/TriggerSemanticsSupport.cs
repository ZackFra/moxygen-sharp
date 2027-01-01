using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class TriggerSemanticsSupport
{
    private static readonly Regex FieldError = new(@"\.\s*(?<field>[A-Za-z_]\w*)\s*\.\s*addError\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Rewrites owner.member.addError(...) so the runtime can tell a field
    // error from an error on a record held by another object.
    public static string Postprocess(string code, string ns)
    {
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
