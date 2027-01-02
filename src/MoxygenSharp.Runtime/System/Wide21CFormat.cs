using System.Text;

namespace Apex.System;

// String.format follows ICU MessageFormat, with every argument passed as text.
internal static class Wide21CFormat
{
    private sealed record Part(string Literal, int Index = -1, string Kind = null, string Style = null, string Name = null);

    internal static string Format<T>(string p, List<T> args, Func<object, string> text, Func<string, int, bool> closes)
    {
        Wide13AText.Arg(p);
        var parts = new global::System.Collections.Generic.List<Part>();
        var named = false;
        var sb = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < p.Length; i++)
        {
            var c = p[i];
            if (c == '\'')
            {
                if (i + 1 < p.Length && p[i + 1] == '\'') { sb.Append('\''); i++; }
                else if (quoted) quoted = false;
                else if (closes(p, i + 1)) quoted = true;
                else sb.Append('\'');
                continue;
            }
            if (c != '{' || quoted) { sb.Append(c); continue; }
            parts.Add(new Part(sb.ToString()));
            sb.Clear();
            i = Argument(p, i + 1, parts, ref named);
        }
        parts.Add(new Part(sb.ToString()));
        foreach (var part in parts)
        {
            if (part.Kind is not (null or "number" or "date" or "time" or "choice" or "plural" or "select" or "selectordinal" or "spellout" or "ordinal" or "duration"))
                throw new StringException("Unknown format type \"" + part.Name + "\"");
            if (part.Kind == "choice" && part.Style.Trim().Length == 0) throw new StringException("Missing choice argument pattern in \"" + Cut(p) + "\"");
        }
        if (named) throw new StringException("This method is not available in MessageFormat objects that use alphanumeric argument names.");

        sb.Clear();
        foreach (var part in parts)
        {
            if (part.Literal != null) { sb.Append(part.Literal); continue; }
            if (args == null || part.Index >= args.Count) { sb.Append('{').Append(part.Index).Append('}'); continue; }
            var value = text(args[part.Index]);
            switch (part.Kind)
            {
                case null: sb.Append(value); break;
                case "number" or "spellout" or "ordinal" or "duration": throw new StringException("Cannot format given Object as a Number");
                case "date" or "time": throw new StringException("Cannot format given Object (java.lang.String) as a Date");
                case "select": sb.Append(Format(Select(part.Style, value, p), args, text, closes)); break;
                default: throw new StringException("'" + value + "' is not a Number");
            }
        }
        return sb.ToString();
    }

    private static StringException Bad(string p, int at) => new($"Bad argument syntax: [at pattern index {at}] \"{Cut(p.Substring(at))}\"");
    private static StringException Open(string p) => new("Unmatched '{' braces in message \"" + Cut(p) + "\"");

    private static string Cut(string s) => s.Length > 24 ? s.Substring(0, 20) + " ..." : s;

    private static int Skip(string p, int i)
    {
        while (i < p.Length && char.IsWhiteSpace(p[i])) i++;
        return i;
    }

    private static bool Word(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static int Argument(string p, int i, global::System.Collections.Generic.List<Part> parts, ref bool named)
    {
        var start = i = Skip(p, i);
        var index = 0;
        if (i < p.Length && char.IsAsciiDigit(p[i]))
        {
            while (i < p.Length && char.IsAsciiDigit(p[i]))
            {
                var next = index * 10L + (p[i++] - '0');
                if (next >= int.MaxValue - 7) throw Bad(p, start);
                index = (int)next;
            }
            if (i - start > 1 && p[start] == '0') throw Bad(p, start);
            if (i < p.Length && Word(p[i])) named = true;
        }
        else if (i < p.Length && Word(p[i])) named = true;
        else if (i < p.Length) throw Bad(p, start);
        while (i < p.Length && Word(p[i])) i++;
        i = Skip(p, i);
        if (i >= p.Length) throw Open(p);
        if (p[i] == '}') { parts.Add(new Part(null, index)); return i; }
        if (p[i] != ',') throw Bad(p, start);

        i = Skip(p, i + 1);
        var from = i;
        while (i < p.Length && char.IsAsciiLetter(p[i])) i++;
        var name = p.Substring(from, i - from);
        i = Skip(p, i);
        if (i >= p.Length) throw Open(p);
        if (name.Length == 0 || p[i] is not (',' or '}')) throw Bad(p, start);
        var kind = name.ToLowerInvariant();
        var complex = kind is "choice" or "plural" or "select" or "selectordinal";
        string style = null;
        if (p[i] == '}')
        {
            if (complex) throw new StringException($"No style field for complex argument: [at pattern index {start}] \"{Cut(p.Substring(start))}\"");
        }
        else
        {
            from = ++i;
            var depth = 0;
            for (; i < p.Length; i++)
            {
                if (p[i] == '\'')
                {
                    var end = p.IndexOf('\'', i + 1);
                    if (end > i) i = end;
                }
                else if (p[i] == '{') depth++;
                else if (p[i] == '}' && depth-- == 0) break;
            }
            if (i >= p.Length) throw Open(p);
            style = p.Substring(from, i - from);
            if (kind == "choice")
            {
                var at = Skip(p, from);
                if (at < i && style.Split('|').Select(o => o.Trim()).Any(o => o.Length == 0 || !char.IsAsciiDigit(o[0]) && o[0] is not ('-' or '.' or '\u221e'))) throw new StringException($"Bad choice pattern syntax: [at pattern index {at}] \"{Cut(p.Substring(at))}\"");
            }
        }
        parts.Add(new Part(null, index, kind, style, name));
        return i;
    }

    private static string Select(string style, string value, string p)
    {
        string other = null;
        for (var i = Skip(style, 0); i < style.Length; i = Skip(style, i))
        {
            var open = style.IndexOf('{', i);
            if (open < 0) break;
            var key = style.Substring(i, open - i).Trim();
            var depth = 0;
            for (i = open + 1; i < style.Length; i++)
            {
                if (style[i] == '{') depth++;
                else if (style[i] == '}' && depth-- == 0) break;
            }
            var body = style.Substring(open + 1, i - open - 1);
            if (key == value) return body;
            if (key == "other") other = body;
            i++;
        }
        return other ?? throw new StringException("Missing 'other' keyword in select pattern in \"" + Cut(p) + "\"");
    }
}
