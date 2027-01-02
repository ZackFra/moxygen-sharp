using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Apex resolves static final String literals before running other static initializers.
internal static class ForwardConstantSupport
{
    private static readonly Regex ClassHead = new(@"\bclass\s+@?\w+[^{;]*\{", RegexOptions.Compiled);
    private static readonly Regex Constant = new(@"(?<=[;{}]\s*)(?:(?:public|private|protected|internal|new)\s+)*static\s+readonly\s+string\s+(?<n>@?\w+)\s*=\s*\u0001+\s*;", RegexOptions.Compiled);
    private static readonly Regex StaticInit = new(@"\bstatic\s+(?:readonly\s+)?[\w.<>?,\[\] ]+?\s+@?\w+\s*=(?!=)", RegexOptions.Compiled);

    public static string Apply(string code)
    {
        if (!code.Contains("static readonly string")) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match head in ClassHead.Matches(masked))
        {
            var open = head.Index + head.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var body = masked.ToCharArray(open, close - open + 1);
            var depth = 0;
            for (var i = 1; i < body.Length - 1; i++)
            {
                if (body[i] == '{') depth++;
                else if (body[i] == '}') depth--;
                else if (depth > 0) body[i] = ' ';
            }
            var flat = new string(body);
            var first = StaticInit.Match(flat);
            if (!first.Success) continue;
            var hoisted = new StringBuilder();
            foreach (Match m in Constant.Matches(flat))
            {
                if (m.Index <= first.Index) continue;
                var before = flat.Substring(first.Index, m.Index - first.Index);
                if (!Regex.IsMatch(before, @"(?<![\w@])" + Regex.Escape(m.Groups["n"].Value) + @"\s*\.")) continue;
                var text = code.Substring(open + m.Index, m.Length);
                hoisted.Append(' ').Append(text.Replace('\n', ' ').Replace('\r', ' '));
                edits.Add((open + m.Index, m.Length, new string(text.Select(c => c is '\n' or '\r' ? c : ' ').ToArray())));
            }
            if (hoisted.Length > 0) edits.Add((open + 1, 0, hoisted.ToString()));
        }
        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits);
    }
}
