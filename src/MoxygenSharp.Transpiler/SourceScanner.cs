using System.Text;

namespace MoxygenSharp.Transpiler;

// Helpers that scan source text while skipping string literals and comments.
internal static class SourceScanner
{
    public static bool IsIdent(char c) => char.IsLetterOrDigit(c) || c == '_';

    // Returns the index just past a literal or comment starting at i, or i when none starts there.
    public static int SkipTrivia(string text, int i, bool csharp)
    {
        var c = text[i];
        if (c == '/' && i + 1 < text.Length)
        {
            if (text[i + 1] == '/')
            {
                var end = text.IndexOf('\n', i);
                return end < 0 ? text.Length : end;
            }

            if (text[i + 1] == '*')
            {
                var end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                return end < 0 ? text.Length : end + 2;
            }

            return i;
        }

        if (csharp && c == '@' && i + 1 < text.Length && text[i + 1] == '"')
        {
            var j = i + 2;
            while (j < text.Length)
            {
                if (text[j] == '"')
                {
                    if (j + 1 < text.Length && text[j + 1] == '"')
                    {
                        j += 2;
                        continue;
                    }

                    return j + 1;
                }

                j++;
            }

            return text.Length;
        }

        if (c == (csharp ? '"' : '\''))
        {
            var j = i + 1;
            while (j < text.Length)
            {
                if (text[j] == '\\')
                {
                    j += 2;
                    continue;
                }

                if (text[j] == c)
                {
                    return j + 1;
                }

                j++;
            }

            return text.Length;
        }

        return i;
    }

    // Same-length copy with literals and comments blanked. Literal quotes are kept as a marker.
    public static string Mask(string text, bool csharp)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < text.Length;)
        {
            var end = SkipTrivia(text, i, csharp);
            if (end == i)
            {
                i++;
                continue;
            }

            var fill = text[i] == '/' ? ' ' : '\u0001';
            for (var j = i; j < end; j++)
            {
                if (chars[j] != '\n' && chars[j] != '\r')
                {
                    chars[j] = fill;
                }
            }

            i = end;
        }

        return new string(chars);
    }

    public static int FindClose(string masked, int open)
    {
        var depth = 0;
        for (var i = open; i < masked.Length; i++)
        {
            var c = masked[i];
            if (c is '(' or '[' or '{')
            {
                depth++;
            }
            else if (c is ')' or ']' or '}')
            {
                if (--depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    public static int NextNonSpace(string text, int i)
    {
        while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        return i;
    }

    public static int PrevNonSpace(string text, int i)
    {
        while (i >= 0 && char.IsWhiteSpace(text[i])) i--;
        return i;
    }

    public static List<string> SplitArgs(string text, bool csharp)
    {
        var masked = Mask(text, csharp);
        var args = new List<string>();
        var depth = 0;
        var generic = 0;
        var start = 0;
        for (var i = 0; i < masked.Length; i++)
        {
            var c = masked[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == '<' && i > 0 && IsIdent(masked[i - 1])) generic++;
            else if (c == '>' && generic > 0) generic--;
            else if (c == ',' && depth == 0 && generic == 0)
            {
                args.Add(text.Substring(start, i - start).Trim());
                start = i + 1;
            }
        }

        args.Add(text.Substring(start).Trim());
        return args;
    }

    public static string Apply(string text, List<(int Start, int Length, string Replacement)> edits)
    {
        if (edits.Count == 0)
        {
            return text;
        }

        var sb = new StringBuilder(text);
        foreach (var edit in edits.OrderByDescending(e => e.Start))
        {
            sb.Remove(edit.Start, edit.Length).Insert(edit.Start, edit.Replacement);
        }

        return sb.ToString();
    }
}
