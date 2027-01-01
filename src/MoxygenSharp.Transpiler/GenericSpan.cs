using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Finds C# generic argument lists so expression scanners do not treat them as comparisons.
internal static class GenericSpan
{
    private static readonly Regex Args = new(@"\G<(?:[\w\.\s,\[\]?:]|<(?<d>)|>(?<-d>))*>(?(d)(?!))", RegexOptions.Compiled);

    // Returns the index of the closing '>' for a generic list opening at `open`, or -1.
    public static int End(string text, int open)
    {
        if (open <= 0 || text[open] != '<' || !(char.IsLetterOrDigit(text[open - 1]) || text[open - 1] == '_'))
        {
            return -1;
        }

        var match = Args.Match(text, open);
        if (!match.Success || match.Length < 3)
        {
            return -1;
        }

        var close = open + match.Length - 1;
        var next = close + 1;
        while (next < text.Length && text[next] == ' ') next++;
        if (next < text.Length && text[next] is '(' or '{' or '.')
        {
            return close;
        }

        var start = open - 1;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] is '_' or '.')) start--;
        return Regex.IsMatch(text.Substring(global::System.Math.Max(0, start - 12), global::System.Math.Min(12, start)), @"\b(new|is|as)\s+$") ? close : -1;
    }

    // Returns the index of the opening '<' for a generic list closing at `close`, or -1.
    public static int Start(string text, int close)
    {
        var depth = 0;
        for (var i = close; i >= 0; i--)
        {
            var ch = text[i];
            if (ch == '>') depth++;
            else if (ch == '<')
            {
                if (--depth == 0) return End(text, i) == close ? i : -1;
            }
            else if (!(char.IsLetterOrDigit(ch) || char.IsWhiteSpace(ch) || ch is '_' or '.' or ',' or '[' or ']' or '?' or ':'))
            {
                return -1;
            }
        }

        return -1;
    }
}
