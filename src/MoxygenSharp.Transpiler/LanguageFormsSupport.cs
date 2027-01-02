using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class LanguageFormsSupport
{
    // C# keywords that are legal Apex identifiers. params, operator, ref and lock are escaped later.
    private static readonly string[] Keywords =
    {
        "fixed", "event", "checked", "unchecked", "out", "base", "internal", "readonly", "sealed", "delegate",
        "as", "is", "in", "using", "namespace", "struct", "typeof", "sizeof", "stackalloc", "unsafe", "extern",
        "explicit", "implicit", "foreach", "uint", "ulong", "ushort", "sbyte", "bool"
    };

    // Words that are also Apex type names, so only their use as variables is renamed.
    private static readonly string[] TypeKeywords = { "object", "string", "int", "decimal", "double", "long", "char", "byte", "float", "short" };

    private static readonly HashSet<string> NonTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "return", "new", "else", "throw", "case", "when", "on", "instanceof", "insert", "update", "upsert", "delete",
        "undelete", "merge", "public", "private", "protected", "global", "static", "final", "transient", "abstract",
        "virtual", "override", "class", "interface", "enum", "extends", "implements", "from", "select", "where", "and",
        "or", "not", "by", "in", "like", "limit", "offset", "order", "group", "having", "as", "is", "out", "with",
        "sharing", "inherited", "without", "testmethod", "webservice", "do", "get", "set", "nulls", "asc", "desc"
    };

    private const string TypePattern = @"(?<![\w\.])(?<type>[A-Za-z_][\w\.]*(?:\s*<[\w\.<>,\s]*>|\s*\[\s*\])?)";

    private static readonly Regex KeywordDeclaration = new(
        TypePattern + @"(?:(?<=>|\])\s*|\s+)(?<name>" + string.Join("|", Keywords.Concat(TypeKeywords)) + @")\s*(?==|;|,|\)|:|\{)",
        RegexOptions.Compiled);

    // The parser reserves these words, which Apex accepts as method names.
    private static readonly Regex SharingMethod = new(@"(?<![\w])(with|without|inherited|tolabel)(?=\s*\()", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Schema.Location and Schema.Address are sObjects distinct from the System types of the same name.
    private static readonly Regex ShadowedObject = new(@"(?<![\w.])Schema\s*\.\s*(Location|Address)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string RenameSharingMethods(string apex, string ns)
    {
        if (ns != "Moxygen" && !string.IsNullOrEmpty(apex) && ShadowedObject.IsMatch(apex))
        {
            var hidden = SourceScanner.Mask(apex, false);
            apex = SourceScanner.Apply(apex, ShadowedObject.Matches(hidden)
                .Select(m => (m.Index, m.Length, char.ToUpperInvariant(m.Groups[1].Value[0]) + m.Groups[1].Value.Substring(1).ToLowerInvariant() + "SObject")).ToList());
        }

        if (ns == "Moxygen" || string.IsNullOrEmpty(apex) || !SharingMethod.IsMatch(apex)) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var queries = QueryRanges(masked);
        return SourceScanner.Apply(apex, SharingMethod.Matches(masked)
            .Where(m => !queries.Any(q => m.Index > q.Start && m.Index < q.End))
            .Select(m => (m.Index, m.Length, m.Value + "_kw")).ToList());
    }

    public static string Preprocess(string apex)
    {
        if (string.IsNullOrEmpty(apex) || !KeywordDeclaration.IsMatch(apex))
        {
            return apex;
        }

        var masked = SourceScanner.Mask(apex, false);
        var edits = new Dictionary<int, (int, int, string)>();
        var queries = QueryRanges(masked);
        foreach (Match decl in KeywordDeclaration.Matches(masked))
        {
            var type = decl.Groups["type"].Value;
            var name = decl.Groups["name"];
            if (NonTypes.Contains(type) || queries.Any(q => name.Index > q.Start && name.Index < q.End))
            {
                continue;
            }

            var isTypeWord = TypeKeywords.Contains(name.Value);
            var before = SourceScanner.PrevNonSpace(masked, decl.Index - 1);
            var prev = before < 0 ? '\0' : masked[before];
            if (isTypeWord && !(prev is '(' or ',' or ';' or '{' or '}' || IsModifierBefore(masked, before)))
            {
                continue;
            }

            var (start, end) = Scope(masked, decl.Index, name.Index);
            if (start < 0)
            {
                continue;
            }

            edits[name.Index] = (name.Index, name.Length, name.Value + "_kw");
            var use = new Regex(@"(?<![\w\.])" + name.Value + @"\b");
            for (var m = use.Match(masked, name.Index + name.Length); m.Success && m.Index < end; m = m.NextMatch())
            {
                var query = queries.FirstOrDefault(q => m.Index > q.Start && m.Index < q.End);
                if (query.End > 0 && !InBind(masked, query.Start, m.Index))
                {
                    continue;
                }

                if (isTypeWord && !IsValueUse(masked, m.Index, m.Length))
                {
                    continue;
                }

                edits[m.Index] = (m.Index, m.Length, m.Value + "_kw");
            }
        }

        return SourceScanner.Apply(apex, edits.Values.ToList());
    }

    private static bool IsModifierBefore(string masked, int before)
    {
        var start = before;
        while (start >= 0 && SourceScanner.IsIdent(masked[start])) start--;
        return masked.Substring(start + 1, before - start) is "final" or "transient";
    }

    // Finds the extent of a local variable or parameter. Fields return (-1, -1).
    private static (int, int) Scope(string masked, int declStart, int nameIndex)
    {
        var stack = new Stack<int>();
        for (var i = 0; i < declStart; i++)
        {
            if (masked[i] is '(' or '{') stack.Push(i);
            else if (masked[i] is ')' or '}' && stack.Count > 0) stack.Pop();
        }

        if (stack.Count == 0)
        {
            return (-1, -1);
        }

        var open = stack.Pop();
        if (masked[open] == '(')
        {
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) return (-1, -1);
            var body = SourceScanner.NextNonSpace(masked, close + 1);
            if (body >= masked.Length || masked[body] == ';') return (nameIndex, close);
            var bodyEnd = masked[body] == '{' ? SourceScanner.FindClose(masked, body) : masked.IndexOf(';', body);
            return (nameIndex, bodyEnd < 0 ? masked.Length : bodyEnd);
        }

        var headerStart = Math.Max(masked.LastIndexOfAny(new[] { ';', '{', '}' }, Math.Max(0, open - 1)), 0);
        var header = masked.Substring(headerStart, open - headerStart);
        if (stack.Count == 0 || Regex.IsMatch(header, @"\b(class|interface|enum)\s+\w+", RegexOptions.IgnoreCase))
        {
            return (-1, -1);
        }

        var end = SourceScanner.FindClose(masked, open);
        return (nameIndex, end < 0 ? masked.Length : end);
    }

    private static bool IsValueUse(string masked, int index, int length)
    {
        var b = SourceScanner.PrevNonSpace(masked, index - 1);
        var a = SourceScanner.NextNonSpace(masked, index + length);
        var prev = b < 0 ? '\0' : masked[b];
        var next = a >= masked.Length ? '\0' : masked[a];
        if (next == '(' || (SourceScanner.IsIdent(next) && !Regex.IsMatch(masked.Substring(a, Math.Min(12, masked.Length - a)), @"^instanceof\b", RegexOptions.IgnoreCase)))
        {
            return false;
        }

        if (prev == '<' && next is '>' or ',')
        {
            return false;
        }

        if (prev == ',' && next == '>')
        {
            return false;
        }

        if (prev == '(' && next == ')' && a + 1 < masked.Length)
        {
            var after = SourceScanner.NextNonSpace(masked, a + 1);
            if (after < masked.Length && (SourceScanner.IsIdent(masked[after]) || masked[after] is '(' or '\u0001'))
            {
                return false;
            }
        }

        var prefix = masked.Substring(Math.Max(0, index - 16), Math.Min(16, index));
        return !Regex.IsMatch(prefix, @"\b(new|instanceof)\s+$", RegexOptions.IgnoreCase);
    }

    private static List<(int Start, int End)> QueryRanges(string masked)
    {
        var ranges = new List<(int, int)>();
        foreach (Match m in Regex.Matches(masked, @"\[\s*(select|find)\b", RegexOptions.IgnoreCase))
        {
            var close = SourceScanner.FindClose(masked, m.Index);
            if (close > 0) ranges.Add((m.Index, close));
        }

        return ranges;
    }

    private static bool InBind(string masked, int queryStart, int index)
    {
        var depth = 0;
        for (var i = index - 1; i > queryStart; i--)
        {
            var c = masked[i];
            if (c is ')' or ']') depth++;
            else if (c is '(' or '[')
            {
                if (depth == 0)
                {
                    var p = SourceScanner.PrevNonSpace(masked, i - 1);
                    if (p >= 0 && masked[p] == ':') return true;
                    if (p < 0 || !SourceScanner.IsIdent(masked[p])) return false;
                }
                else depth--;
            }
            else if (depth == 0)
            {
                if (c == ':') return true;
                if (!SourceScanner.IsIdent(c) && c != '.' && !(char.IsWhiteSpace(c) && masked[SourceScanner.PrevNonSpace(masked, i)] == ':')) return false;
            }
        }

        return false;
    }

    public static string Postprocess(string code)
    {
        if (code.Contains("AccessLevel", StringComparison.Ordinal))
        {
            var masked = SourceScanner.Mask(code, true);
            code = SourceScanner.Apply(code, Regex.Matches(masked, @"(?<![\w\.])AccessLevel\b(?=\s*(?:@?\w|[,>)\]]))")
                .Select(m => (m.Index, m.Length, "Apex.System.System.AccessLevel")).ToList());
        }

        if (code.Contains("switch (", StringComparison.Ordinal))
        {
            code = ScopeSwitchCases(code);
        }

        if (code.Contains("??", StringComparison.Ordinal))
        {
            code = NullableCoalescedLocals(code);
        }

        if (code.Contains("?.", StringComparison.Ordinal))
        {
            code = UnwrapSafeNavigation(code);
        }

        return code;
    }

    // Each Apex when-block has its own scope; C# shares one scope across case labels.
    private static string ScopeSwitchCases(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Regex.Matches(masked, @"\bswitch \("))
        {
            var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
            if (close < 0) continue;
            var open = SourceScanner.NextNonSpace(masked, close + 1);
            if (open >= masked.Length || masked[open] != '{') continue;
            var end = SourceScanner.FindClose(masked, open);
            if (end < 0) continue;

            var sections = new List<(int Body, int End)>();
            var body = -1;
            for (var i = open + 1; i < end; i++)
            {
                var c = masked[i];
                if (c is '(' or '{' or '[')
                {
                    var skip = SourceScanner.FindClose(masked, i);
                    if (skip < 0) break;
                    i = skip;
                    continue;
                }

                if ((c != 'c' && c != 'd') || SourceScanner.IsIdent(masked[i - 1])) continue;
                var label = Regex.Match(masked.Substring(i, Math.Min(300, end - i)), @"^(?:case\s[^:;{}]*|default\s*):");
                if (!label.Success) continue;
                if (body >= 0 && !string.IsNullOrWhiteSpace(masked.Substring(body, i - body)))
                {
                    sections.Add((body, i));
                }

                body = i + label.Length;
                i = body - 1;
            }

            if (body >= 0) sections.Add((body, end));
            var declares = sections.Any(s => Regex.IsMatch(masked.Substring(s.Body, s.End - s.Body),
                @"(?m)^\s*(?!return\b|throw\b|goto\b|break\b|continue\b|new\b|else\b)[A-Za-z_][\w\.<>,\?\[\]]*(?:,\s*[\w\.<>]+>)*\s+@?\w+\s*(?:=|;)"));
            if (!declares) continue;
            foreach (var s in sections)
            {
                var stop = SourceScanner.PrevNonSpace(code, s.End - 1) + 1;
                edits.Add((s.Body, 0, " {"));
                edits.Add((stop, 0, "\n}"));
            }
        }

        return SourceScanner.Apply(code, edits);
    }

    // A primitive local initialized to null and later coalesced has to be nullable in C#.
    private static string NullableCoalescedLocals(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Regex.Matches(masked, @"(?m)^[ \t]*(?<type>int|long|decimal|double|bool)\s+(?<name>@?\w+)\s*=\s*(?:null|default)\s*;"))
        {
            var end = m.Index + m.Length;
            var depth = 0;
            while (end < masked.Length)
            {
                if (masked[end] == '{') depth++;
                else if (masked[end] == '}' && --depth < 0) break;
                end++;
            }

            var rest = masked.Substring(m.Index + m.Length, end - m.Index - m.Length);
            if (Regex.IsMatch(rest, @"(?<![\w\.])" + Regex.Escape(m.Groups["name"].Value) + @"\s*\?\?"))
            {
                var type = m.Groups["type"];
                edits.Add((type.Index + type.Length, 0, "?"));
            }
        }

        return SourceScanner.Apply(code, edits);
    }

    private static bool IsPlainSafeNavigation(string value) =>
        value.Contains("?.") && !value.Contains("??") &&
        !Regex.IsMatch(value, @"\?(?!\.)|==|!=|&&|\|\||[<>!]|[+\-*/%]");

    private static string UnwrapSafeNavigation(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        var spans = new List<(int Start, int Length)>();
        void Consider(int start, int length)
        {
            var value = masked.Substring(start, length);
            var trimmed = value.Trim();
            if (IsPlainSafeNavigation(trimmed))
            {
                spans.Add((start + value.IndexOf(trimmed, StringComparison.Ordinal), trimmed.Length));
            }
        }

        const string primitive = @"(?<![\w\.])(?:int|long|decimal|double|bool)\s+@?\w+";
        foreach (Match m in Regex.Matches(masked, primitive + @"\s*=\s*(?<expr>[^;]+);"))
        {
            Consider(m.Groups["expr"].Index, m.Groups["expr"].Length);
        }

        foreach (Match m in Regex.Matches(masked, primitive + @"\s*\([^)]*\)\s*\{"))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            foreach (Match r in Regex.Matches(masked.Substring(open, close - open), @"\breturn\s+(?<expr>[^;]+);"))
            {
                Consider(open + r.Groups["expr"].Index, r.Groups["expr"].Length);
            }
        }

        foreach (Match m in Regex.Matches(masked, @"\b(?:if|while)\s*\("))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close > open) Consider(open + 1, close - open - 1);
        }

        return SourceScanner.Apply(code, spans
            .Select(s => (s.Start, s.Length, "ApexNullSafe.Value(" + code.Substring(s.Start, s.Length) + ")"))
            .ToList());
    }
}
