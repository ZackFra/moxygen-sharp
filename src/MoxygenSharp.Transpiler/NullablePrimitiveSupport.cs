using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Maps Apex primitives in user code to nullable runtime wrapper types.
// The Moxygen engine keeps plain C# value types.
internal static class NullablePrimitiveSupport
{
    private const string Prim = "(?:int|long|decimal|double|bool)";

    private static readonly Dictionary<string, string> Names = new()
    {
        ["int"] = "Integer", ["long"] = "Long", ["decimal"] = "Decimal", ["double"] = "Double", ["bool"] = "Boolean"
    };

    private static readonly HashSet<string> Modifiers = new()
    {
        "public", "private", "protected", "internal", "static", "readonly", "virtual", "override", "abstract", "new", "sealed", "volatile"
    };

    private static readonly HashSet<string> NotCalls = new() { "if", "while", "for", "foreach", "switch", "catch", "return", "using", "lock",
        // Built-in collection methods share these names and unbox their own arguments.
        "put", "add", "set", "contains", "get", "remove", "containsKey", "indexOf" };

    private sealed class Context
    {
        public HashSet<string> ObjectNames = new();
        public HashSet<string> Enums = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> PrimitiveNames = new();
        public HashSet<(string, int, int)> ObjectParams = new();
        public HashSet<(string, int, int)> OtherParams = new();
    }

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (string.Equals(ns, "Moxygen", StringComparison.Ordinal))
        {
            return;
        }

        var files = results.Where(r => r.Success).Select(r => r.OutputPath).Distinct().ToList();
        var context = new Context();
        foreach (var file in files)
        {
            Collect(SourceScanner.Mask(File.ReadAllText(file), true), context);
        }

        context.ObjectParams.ExceptWith(context.OtherParams);
        foreach (var file in files)
        {
            File.WriteAllText(file, Rewrite(File.ReadAllText(file), context));
        }
    }

    private static void Collect(string masked, Context context)
    {
        foreach (Match m in Regex.Matches(masked, @"\benum\s+@?(\w+)")) context.Enums.Add(m.Groups[1].Value);

        foreach (Match m in Regex.Matches(masked, @"(?<![\w\.])" + Prim + @"\??\s+(@?\w+)\b"))
        {
            context.PrimitiveNames.Add(m.Groups[1].Value);
        }

        foreach (Match m in Regex.Matches(masked, @"\b(?:List|Set|Map<[^,<>]+,)\s*<?\s*" + Prim + @"\??>\s+(@?\w+)\b"))
        {
            context.PrimitiveNames.Add(m.Groups[1].Value);
        }

        foreach (Match m in Regex.Matches(masked, @"(?<![\w\.])object\s+(@?\w+)\s*(?=[=;,)])"))
        {
            context.ObjectNames.Add(m.Groups[1].Value);
        }

        foreach (Match m in Regex.Matches(masked, @"(?m)^[ \t]*(?:\[[^\]\n]*\][ \t]*)*(?:[\w\.<>\[\],\?][\w\.<>\[\],\? \t]*?[ \t])?(@?\w+)[ \t]*\(([^()]*)\)\s*(?:\{|;|:)"))
        {
            var name = m.Groups[1].Value;
            if (NotCalls.Contains(name) || string.IsNullOrWhiteSpace(m.Groups[2].Value)) continue;
            var ps = SourceScanner.SplitArgs(m.Groups[2].Value, true);
            if (!ps.All(p => Regex.IsMatch(p, @"^[\w\.<>\[\],\? ]+\s+@?\w+$"))) continue;
            for (var i = 0; i < ps.Count; i++)
            {
                (ps[i].StartsWith("object ", StringComparison.Ordinal) ? context.ObjectParams : context.OtherParams).Add((name, ps.Count, i));
            }
        }
    }

    private static string Rewrite(string code, Context context)
    {
        code = Unwrap(code);
        if (code.Contains("new CustomIterator<")) code = code.Replace("(source.hasNext, source.next)", "(() => source.hasNext(), source.next)");
        code = WrapDivisors(WrapUnboxedOperands(ExtendCasts(code)));
        code = FixComparisons(code);
        code = CoerceConditions(code);
        code = RewriteCasts(code);
        code = BoxObjects(code, context);
        code = WrapCalls(code);
        return MapTypes(code, context);
    }

    private static string Edit(string code, Func<string, List<(int, int, string)>> find) =>
        SourceScanner.Apply(code, find(SourceScanner.Mask(code, true)));

    // Drops the conversions that only existed because primitives were value types.
    private static string Unwrap(string code)
    {
        code = Edit(code, masked =>
        {
            var edits = new List<(int, int, string)>();
            foreach (Match m in Regex.Matches(masked, @"ApexNullSafe\.Value\("))
            {
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var before = masked.Substring(Math.Max(0, m.Index - 12), Math.Min(12, m.Index));
                if (Regex.IsMatch(before, @"\b(if|while)\s*\($")) continue;
                edits.Add((m.Index, m.Length, ""));
                edits.Add((close, 1, ""));
            }

            return edits;
        });

        return Edit(code, masked => Regex.Matches(masked, @"\.GetValueOrDefault\(\)")
            .Select(m => (m.Index, m.Length, "")).ToList());
    }

    // The earlier unboxing rewrite stops at the first call of a chained cast operand.
    private static string ExtendCasts(string code)
    {
        if (!code.Contains("ApexUnbox.To", StringComparison.Ordinal)) return code;
        return Edit(code, masked =>
        {
            var edits = new List<(int, int, string)>();
            foreach (Match m in Regex.Matches(masked, @"\bApexUnbox\.To(?:Decimal|Int)\("))
            {
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0 || masked[open + 1] == '(' || close + 1 >= masked.Length) continue;
                if (masked[close + 1] is not ('.' or '[')) continue;
                var end = OperandEnd(masked, close + 1);
                if (end <= close + 1) continue;
                edits.Add((close, 1, ""));
                edits.Add((end, 0, ")"));
            }

            return edits;
        });
    }

    // Casts read from a map stay nullable CLR values; arithmetic and math calls need the wrapper operators.
    private static string WrapUnboxedOperands(string code)
    {
        if (!code.Contains("ApexUnbox.To", StringComparison.Ordinal)) return code;
        return Edit(code, masked =>
        {
            var edits = new List<(int, int, string)>();
            foreach (Match m in Regex.Matches(masked, @"(?<![\w.])ApexUnbox(?=\.To(?:Decimal|Int)\()"))
            {
                var open = masked.IndexOf('(', m.Index);
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var end = OperandEnd(masked, m.Index);
                if (end <= close) continue;
                var b = SourceScanner.PrevNonSpace(masked, m.Index - 1);
                if (b >= 0 && masked[b] == '(' && end == close + 1)
                {
                    var wrap = SourceScanner.NextNonSpace(masked, end);
                    if (wrap < masked.Length && masked[wrap] == ')' && OperandEnd(masked, b) > wrap + 1) { end = OperandEnd(masked, b); b = SourceScanner.PrevNonSpace(masked, b - 1); }
                }
                var a = SourceScanner.NextNonSpace(masked, end);
                if (b < 1 || a >= masked.Length - 1) continue;
                var c = masked[b]; var d = masked[a];
                var left = c is '*' or '/' or '+' or '-' && masked[b - 1] != c;
                var right = d is '*' or '/' or '+' or '-' && masked[a + 1] != d && masked[a + 1] != '=';
                var math = false;
                if (c is '(' or ',' && d is ')' or ',' && end == close + 1)
                {
                    var depth = 0; var i = b;
                    for (; i >= 0; i--)
                    {
                        if (masked[i] == ')') depth++;
                        else if (masked[i] == '(' && depth-- == 0) break;
                        else if (masked[i] is ';' or '{' or '}') { i = -1; break; }
                    }
                    math = i > 0 && Regex.IsMatch(masked.Substring(Math.Max(0, i - 40), Math.Min(40, i)), @"\bMath\.\w+\s*$");
                }
                if (left || right || math) edits.Add((m.Index, m.Length, "ApexUnboxValue"));
            }
            return edits;
        });
    }

    // Decimal.divide accepts the Double results of Math functions.
    private static string WrapDivisors(string code)
    {
        if (!code.Contains(".divide(", StringComparison.Ordinal)) return code;
        return Edit(code, masked =>
        {
            var edits = new List<(int, int, string)>();
            foreach (Match m in Regex.Matches(masked, @"\.divide\(\s*(?=(?:Apex)?Math\.(?:cos|cosh|sin|sinh|tan|tanh|acos|asin|atan|atan2|exp|log|log10|sqrt|cbrt|pow|ceil|floor|rint|random)\()"))
            {
                var open = m.Index + 7;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var args = Split(masked, open + 1, close);
                if (args.Count < 2) continue;
                edits.Add((args[0].Item1, 0, "ApexBoxing.ToDecimal("));
                edits.Add((args[0].Item2, 0, ")"));
            }
            return edits;
        });
    }

    // String comparison rewrites are chosen by variable name, which may be numeric in this scope.
    private static string FixComparisons(string code) =>
        code.Contains("string.CompareOrdinal(", StringComparison.Ordinal)
            ? Edit(code, masked => Regex.Matches(masked, @"(?<![\w\.])string\.CompareOrdinal(?=\(\w+, \w+\) (?:<=|>=|<|>) 0)")
                .Select(m => (m.Index, m.Length, "ApexBoxing.Compare")).ToList())
            : code;

    private static readonly Regex Chain = new(@"(?<![\w\.@:])@?[A-Za-z_]\w*(?=\??\.|\[|\()");

    // Nullable checkbox fields and safe navigation yield bool?, which C# rejects as a condition.
    private static string CoerceConditions(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        var spans = new List<(int, int)>();
        for (var m = Chain.Match(masked); m.Success; m = m.NextMatch())
        {
            var start = m.Index;
            var end = OperandEnd(masked, start);
            if (end <= start) continue;
            var text = masked.Substring(start, end - start);
            var before = SourceScanner.PrevNonSpace(masked, start - 1);
            var after = SourceScanner.NextNonSpace(masked, end);
            if (before < 0 || after >= masked.Length) continue;
            var negated = masked[before] == '!';
            var lead = negated ? SourceScanner.PrevNonSpace(masked, before - 1) : before;
            if (lead < 0) continue;
            var tail = Regex.Match(text, @"\.@?(\w+)$");
            var field = tail.Success && char.IsUpper(tail.Groups[1].Value[0]);
            var safe = text.Contains("?.", StringComparison.Ordinal) && !Regex.IsMatch(text, @"^(?:global::)?(?:Apex\.System\.)?Apex[A-Z]\w*\.\w+\(");
            if (!field && !safe) continue;
            if (text.StartsWith("ApexNullSafe.", StringComparison.Ordinal) || text.StartsWith("global", StringComparison.Ordinal)) continue;

            var c = masked[lead];
            var logic = c is '&' or '|' && lead > 0 && masked[lead - 1] == c;
            var left = logic || c is '(' or '?' or ':' or '=' or ',' ||
                       (negated && c is ';' or '{') || WordBefore(masked, lead + 1) == "return";
            if (!left) continue;
            if (c == '=' && lead > 0 && masked[lead - 1] is '=' or '!' or '<' or '>') continue;
            if (c == '?' && lead > 0 && masked[lead - 1] == '?') continue;
            if (c == ':' && lead > 0 && masked[lead - 1] == ':') continue;
            var d = masked[after];
            var d2 = after + 1 < masked.Length ? masked[after + 1] : ' ';
            var right = (d is '&' or '|' && d2 == d) || (d == '?' && d2 is not ('?' or '.' or '['));
            if (!right && d == ')' && c == '(')
            {
                var word = WordBefore(masked, lead);
                right = word is "if" or "while" || (negated && word == null);
            }

            if (!right && logic && d is ')' or ';') right = true;
            if (!right && negated && d is ';' or ',' or ')' or ':') right = true;
            if (right) spans.Add((start, end));
        }

        code = Wrap(code, spans, "ApexBoxing.Truth(");
        // Arithmetic over wrappers is a plain value, so safe navigation on it is an ordinary call.
        return Edit(code, s =>
        {
            var edits = new List<(int, int, string)>();
            foreach (Match m in Regex.Matches(s, @"\)\?\.(?=(?:intValue|longValue|doubleValue|round|abs|setScale|divide|format|toPlainString|scale|precision|stripTrailingZeros|pow)\()"))
            {
                var depth = 0;
                var open = m.Index;
                for (; open >= 0; open--)
                {
                    if (s[open] == ')') depth++;
                    else if (s[open] == '(' && --depth == 0) break;
                }

                if (open < 0) continue;
                var prev = SourceScanner.PrevNonSpace(s, open - 1);
                if (prev >= 0 && (SourceScanner.IsIdent(s[prev]) || s[prev] is ')' or '>')) continue;
                var inner = s.Substring(open + 1, m.Index - open - 1);
                if (Regex.IsMatch(inner, @"[\w\)]\s*[+\-*/%]\s*[\w(]|[\w\)]\s[+\-*/%]|[+\-*/%]\s[\w(]")) edits.Add((m.Index + 1, 1, ""));
            }

            return edits;
        });
    }

    private static string RewriteCasts(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        var matches = Regex.Matches(masked, @"(?<![\w\)\]])\(\s*(" + Prim + @")\??\s*\)").Cast<Match>().Reverse();
        foreach (var m in matches)
        {
            var start = SourceScanner.NextNonSpace(masked, m.Index + m.Length);
            var end = OperandEnd(masked, start);
            if (end <= start) continue;
            var operand = code.Substring(start, end - start);
            var call = operand == "null" ? "ApexBoxing.Null" + Names[m.Groups[1].Value] + "()" : "ApexBoxing.To" + Names[m.Groups[1].Value] + "(" + operand + ")";
            code = code.Substring(0, m.Index) + call + code.Substring(end);
            masked = masked.Substring(0, m.Index) + SourceScanner.Mask(call, true) + masked.Substring(end);
        }

        return code;
    }

    private static int OperandEnd(string s, int i)
    {
        if (i >= s.Length) return i;
        var start = i;
        if (s[i] is '-' or '!' or '~')
        {
            i = SourceScanner.NextNonSpace(s, i + 1);
            if (i >= s.Length) return start;
        }

        if (string.CompareOrdinal(s, i, "new ", 0, 4) == 0)
        {
            i += 4;
            while (i < s.Length && (SourceScanner.IsIdent(s[i]) || s[i] is '.' or '<' or '>' or ',' or ' ')) i++;
        }

        if (i < s.Length && s[i] == '(')
        {
            var close = SourceScanner.FindClose(s, i);
            if (close < 0) return start;
            i = close + 1;
        }
        else if (s[i] == '\u0001')
        {
            while (i < s.Length && s[i] == '\u0001') i++;
        }
        else if (char.IsDigit(s[i]))
        {
            while (i < s.Length && (SourceScanner.IsIdent(s[i]) || (s[i] == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1])))) i++;
            return i;
        }

        while (i < s.Length)
        {
            var c = s[i];
            if (SourceScanner.IsIdent(c) || c is '.' or '@') { i++; continue; }
            if (c == ':' && i + 1 < s.Length && s[i + 1] == ':') { i += 2; continue; }
            if (c == '?' && i + 1 < s.Length && s[i + 1] == '.') { i++; continue; }
            if (c == '<' && i > start)
            {
                var g = Regex.Match(s.Substring(i, Math.Min(200, s.Length - i)), @"^<[\w\.<>,\?\[\]: ]+>(?=\()");
                if (g.Success) { i += g.Length; continue; }
                break;
            }

            if ((c is '(' or '[' || (c == '{' && string.CompareOrdinal(s, start, "new ", 0, 4) == 0)) && i > start)
            {
                var close = SourceScanner.FindClose(s, i);
                if (close < 0) break;
                i = close + 1;
                continue;
            }

            break;
        }

        return i;
    }

    // Values stored as Object keep their plain CLR form so instanceof and runtime consumers see it.
    private static string BoxObjects(string code, Context context)
    {
        var masked = SourceScanner.Mask(code, true);
        var spans = new List<(int Start, int End)>();

        void Add(int start, int end)
        {
            start = SourceScanner.NextNonSpace(masked, start);
            end = SourceScanner.PrevNonSpace(masked, end - 1) + 1;
            if (end <= start) return;
            var text = masked.Substring(start, end - start);
            if (!MayBePrimitive(text, context)) return;
            spans.Add((start, end));
        }

        // The same name often has another type in this file; boxing there would not compile.
        var typed = new HashSet<string>();
        foreach (Match m in Regex.Matches(masked, @"(?<![\w@])([A-Za-z_][\w\.]*(?:<[\w\.<>,\? ]+>)?\??)\s+(@?[A-Za-z_]\w*)\s*(?=[=;,)]|\{\s*(?:private\s+)?[gs]et|\bin\b)"))
        {
            var type = m.Groups[1].Value;
            if (type is "object" or "return" or "else" or "in" or "is" or "as" or "new" or "case" || Modifiers.Contains(type)) continue;
            typed.Add(m.Groups[2].Value);
        }

        foreach (Match m in Regex.Matches(masked, @"(?<![\w])(@?\w+)\s*=(?![=>])"))
        {
            var name = m.Groups[1].Value;
            if (!context.ObjectNames.Contains(name)) continue;
            if (typed.Contains(name) && WordBefore(masked, m.Index) != "object") continue;
            var before = WordBefore(masked, m.Index);
            if (before != null && before != "object" && !Modifiers.Contains(before) && before != "else") continue;
            if (before != null && Modifiers.Contains(before)) continue;
            var end = StatementEnd(masked, m.Index + m.Length);
            if (end > 0 && masked[end] == ';') Add(m.Index + m.Length, end);
        }

        foreach (Match m in Regex.Matches(masked, @"(?<![\w\.])" + Prim + @"\??\s+(@?\w+)\b"))
        {
            context.PrimitiveNames.Add(m.Groups[1].Value);
        }

        foreach (Match m in Regex.Matches(masked, @"\b(?:List|Set|Map<[^,<>]+,)\s*<?\s*" + Prim + @"\??>\s+(@?\w+)\b"))
        {
            context.PrimitiveNames.Add(m.Groups[1].Value);
        }

        foreach (Match m in Regex.Matches(masked, @"(?<![\w\.])object\s+@?\w+\s*\([^)]*\)\s*\{"))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            foreach (Match r in Regex.Matches(masked.Substring(open, close - open), @"\breturn\s+"))
            {
                var start = open + r.Index + r.Length;
                var end = StatementEnd(masked, start);
                if (end > 0) Add(start, end);
            }
        }

        foreach (Match m in Regex.Matches(masked, @"new\s+(?:List|Set|Map)<[^<>{}]*\bobject\s*>\s*(?:\(\s*\))?\s*\{"))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            foreach (var (a, b) in Split(masked, open + 1, close))
            {
                var first = SourceScanner.NextNonSpace(masked, a);
                if (first < b && masked[first] == '{')
                {
                    var inner = SourceScanner.FindClose(masked, first);
                    var pair = Split(masked, first + 1, inner);
                    if (pair.Count == 2) Add(pair[1].Item1, pair[1].Item2);
                }
                else Add(a, b);
            }
        }

        if (context.ObjectParams.Count > 0)
        {
            var names = context.ObjectParams.Select(p => p.Item1).ToHashSet();
            foreach (Match m in Regex.Matches(masked, @"(?<![\w@])(@?\w+)\s*\("))
            {
                var name = m.Groups[1].Value;
                if (!names.Contains(name)) continue;
                var before = WordBefore(masked, m.Index);
                if (before != null && before is not ("new" or "return" or "else")) continue;
                var prev = SourceScanner.PrevNonSpace(masked, m.Index - 1);
                if (prev > 0 && masked[prev] == '>' && masked[prev - 1] != '=') continue;
                if (prev > 0 && masked[prev] == '.' && WordBefore(masked, prev) is "Math" or "ApexMath") continue;
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var args = Split(masked, open + 1, close);
                for (var i = 0; i < args.Count; i++)
                {
                    if (context.ObjectParams.Contains((name, args.Count, i))) Add(args[i].Item1, args[i].Item2);
                }
            }
        }

        return Wrap(code, spans, "ApexBoxing.Box(");
    }

    private static bool MayBePrimitive(string text, Context context)
    {
        if (text.StartsWith("new ", StringComparison.Ordinal) || text.StartsWith("global::", StringComparison.Ordinal) || text.StartsWith("Soql.", StringComparison.Ordinal) || text.Contains('\u0001') && !text.Contains(".get(")) return false;
        if (text.StartsWith("ApexBoxing.To", StringComparison.Ordinal)) return true;
        var head = Regex.Match(text, @"^(@?\w+)(?:\??\.\w+)*");
        if (!head.Success) return false;
        if (Wide6CCompat.IsParameter(text)) return false;
        if (Regex.IsMatch(text, @"^@?\w+\s*(\[|\??\.(get|remove|put)\s*\()")) return context.PrimitiveNames.Contains(head.Groups[1].Value);
        var last = Regex.Match(text, @"(@?\w+)\s*(\(|$)");
        if (last.Success && context.PrimitiveNames.Contains(last.Groups[1].Value)) return true;
        var coalesce = Regex.Match(text, @"(@?\w+)\s*\?\?");
        return coalesce.Success && context.PrimitiveNames.Contains(coalesce.Groups[1].Value);
    }

    private static string WrapCalls(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        var spans = new List<(int, int)>();
        foreach (Match m in Regex.Matches(masked, @"\bswitch\s*\("))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close > open) spans.Add((open + 1, close));
        }

        code = Wrap(code, spans, "ApexBoxing.Switch(");
        masked = SourceScanner.Mask(code, true);
        spans.Clear();
        var conditional = new List<(int, int)>();
        foreach (Match m in Regex.Matches(masked, @"\.(writeNumber|writeNumberField)\s*\("))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var args = Split(masked, open + 1, close);
            if (args.Count == (m.Groups[1].Value == "writeNumber" ? 1 : 2)) spans.Add(args[^1]);
        }

        foreach (Match m in Regex.Matches(masked, @"(?<![\w\.])(?:System\.)?Math\.(?:min|max|mod)\s*\("))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            foreach (var (a, b) in Split(masked, open + 1, close))
            {
                var arg = masked.Substring(a, b - a);
                if (Regex.IsMatch(arg, @"(?<!\?)\?(?![?.\[])") && !Regex.IsMatch(arg, @"[?:]\s*null\b|\bis\b|=>"))
                    conditional.Add((a, b));
            }
        }

        code = Wrap(code, conditional, "ApexMath.Arg(");
        masked = SourceScanner.Mask(code, true);
        foreach (Match m in Regex.Matches(masked, @"((?:@?\w+\.)*)(@?\w+)\s+is\s+" + Prim + @"\b"))
        {
            var start = m.Index;
            if (start > 0 && masked[start - 1] is '.' or ')' or ']') continue;
            spans.Add((start, start + m.Groups[1].Length + m.Groups[2].Length));
        }

        foreach (Match m in Regex.Matches(masked, @"(?<![\w.\)])((?:@?\w+\.)+get\([^()]*\))\s*is\s+" + Prim + @"\b(?!\s*[\[?])"))
            spans.Add((m.Index, m.Index + m.Groups[1].Length));

        code = Wrap(code, spans, "ApexBoxing.Plain(");
        return Edit(code, s => Regex.Matches(s, @"(?<![\w\.])(?:System\.)?Math(?=\.\w+\s*\()")
            .Select(m => (m.Index, m.Length, "ApexMath")).ToList());
    }

    private static string Wrap(string code, List<(int Start, int End)> spans, string prefix)
    {
        if (spans.Count == 0) return code;
        var opens = spans.Distinct().GroupBy(s => s.Start).ToDictionary(g => g.Key, g => g.Count());
        var closes = spans.Distinct().GroupBy(s => s.End).ToDictionary(g => g.Key, g => g.Count());
        var sb = new StringBuilder(code.Length + spans.Count * 20);
        for (var i = 0; i <= code.Length; i++)
        {
            if (closes.TryGetValue(i, out var c)) sb.Append(')', c);
            if (opens.TryGetValue(i, out var o)) for (var k = 0; k < o; k++) sb.Append(prefix);
            if (i < code.Length) sb.Append(code[i]);
        }

        return sb.ToString();
    }

    // An override of a user-declared hasNext keeps the boxed return type of its base method.
    private static bool UserHasNext(string masked, int at)
    {
        var decl = Regex.Matches(masked.Substring(0, at), @"\bclass\s+@?\w+\s*:\s*([^{]+)").LastOrDefault();
        if (decl == null) return false;
        var first = decl.Groups[1].Value.Split(',')[0].Trim();
        if (first.Contains('<') || first.Contains('.')) return false;
        return Regex.IsMatch(masked, @"\bclass\s+" + Regex.Escape(first) + @"\b[^{]*\{") && Regex.IsMatch(masked, @"\b(?:virtual|abstract)\s+bool\??\s+hasNext\s*\(");
    }

    private static string MapTypes(string code, Context context)
    {
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        edits.AddRange(BridgeInterfaces(code, masked));

        foreach (Match m in Regex.Matches(masked, @"(?<![\w\.@])(" + Prim + @")\b(\?)?"))
        {
            var next = SourceScanner.NextNonSpace(masked, m.Index + m.Length);
            if (next < masked.Length && masked[next] == '.') continue;
            var before = WordBefore(masked, m.Index);
            // Iterator<T>.hasNext is a virtual runtime method and keeps its plain return type.
            if (m.Groups[1].Value == "bool" && before == "override" && !UserHasNext(masked, m.Index) && Regex.IsMatch(masked.Substring(m.Index + m.Length, Math.Min(40, masked.Length - m.Index - m.Length)), @"^\s+hasNext\s*\(")) continue;
            if (m.Groups[1].Value == "bool" && AsyncCompatSupport.IteratorInterfaces is { Count: > 0 } iterIfaces && Regex.IsMatch(masked.Substring(m.Index + m.Length, Math.Min(40, masked.Length - m.Index - m.Length)), @"^\s+hasNext\s*\(\s*\)\s*;"))
            {
                var decl = Regex.Matches(masked.Substring(0, m.Index), @"\binterface\s+(\w+)").LastOrDefault();
                if (decl != null && iterIfaces.ContainsKey(decl.Groups[1].Value)) continue;
            }
            if (before is "is" or "as" or "case" or "const") continue;
            var b = SourceScanner.PrevNonSpace(masked, m.Index - 1);
            if (b >= 5 && masked.Substring(b - 5, 6) == "typeof" && !m.Groups[2].Success) continue;
            edits.Add((m.Index, m.Length, "Apex" + Names[m.Groups[1].Value]));
            var local = Regex.Match(masked.Substring(m.Index + m.Length, Math.Min(120, masked.Length - m.Index - m.Length)), @"^\s+@?\w+\s*;");
            if (local.Success && before == null && b >= 0 && masked[b] is ';' or '{' or '}' or ':')
                edits.Add((m.Index + m.Length + local.Length - 1, 0, " = null"));
        }

        // Apex locals start out null; C# rejects reading them before assignment.
        foreach (Match m in Regex.Matches(masked, @"(?m)^[ \t]*(?<type>[A-Z][\w\.]*(?:<[\w\.<>,\? ]+>)?|string|object)[ \t]+@?[A-Za-z_]\w*[ \t]*;"))
        {
            var type = m.Groups["type"].Value;
            var simple = type.Split('<')[0].Split('.')[^1];
            if (type.Contains('.') && !type.Contains('<') || Enums.Contains(simple) || context.Enums.Contains(simple)) continue;
            if (type is "RoundingMode" or "AccessType" or "Quiddity" or "JSONToken" or "TriggerOperation" or "LoggingLevel" or "XmlTag" or "DisplayType" or "SoapType" or "ParentJobResult" or "DomainType" or "ApplicationReadWriteMode") continue;
            edits.Add((m.Index + m.Length - 1, 0, " = default"));
        }

        return SourceScanner.Apply(code, edits);
    }

    private static readonly HashSet<string> Enums = LoadEnums();

    private static HashSet<string> LoadEnums()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var asm = typeof(NullablePrimitiveSupport).Assembly;
        foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith("RtSrc.", StringComparison.Ordinal) || n == "SchemaCatalog.source"))
        {
            using var reader = new StreamReader(asm.GetManifestResourceStream(res));
            foreach (Match m in Regex.Matches(reader.ReadToEnd(), @"\b(?:enum|struct)\s+(\w+)")) names.Add(m.Groups[1].Value);
        }

        return names;
    }

    // Runtime interfaces declare plain value types; an explicit implementation forwards to the user method.
    private static List<(int, int, string)> BridgeInterfaces(string code, string masked)
    {
        var edits = new List<(int, int, string)>();
        foreach (Match cls in Regex.Matches(masked, @"\bclass\s+@?\w+\s*:\s*([^{]+)\{"))
        {
            var open = cls.Index + cls.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var bases = cls.Groups[1].Value;
            var body = masked.Substring(open + 1, close - open - 1);
            var bridges = new StringBuilder();
            void Bridge(string iface, string type, string name, string parameters, string args) =>
                bridges.Append($" {type} {iface}.{name}({parameters}) => {Wide11ACompat.Compared(name, $"this.{name}({args})")}; ");

            var indirect = Regex.IsMatch(masked.Substring(Math.Max(0, cls.Index - 160), Math.Min(160, cls.Index)), @"ApexIndirectComparableAttribute\][^;{}]*$");
            if ((indirect || Regex.IsMatch(bases, @"(?<![\w])(?:System\.)?Comparable\b")) && Regex.IsMatch(body, @"\b(?:int\??|ApexInteger)\s+compareTo\s*\(\s*object\s"))
                Bridge("Comparable", "int", "compareTo", "object other", "other");
            if (Regex.IsMatch(bases, @"\bInstallContext\b"))
            {
                foreach (var name in new[] { "isUpgrade", "isPush" })
                    if (Regex.IsMatch(body, @"\bbool\??\s+" + name + @"\s*\(\s*\)")) Bridge("InstallContext", "bool", name, "", "");
            }

            var cmp = Regex.Match(bases, @"\bComparator\s*<(.+)>");
            if (cmp.Success)
            {
                var inner = cmp.Groups[1].Value;
                var depth = 0;
                for (var i = 0; i < inner.Length; i++)
                {
                    if (inner[i] == '<') depth++;
                    else if (inner[i] == '>' && --depth < 0) { inner = inner.Substring(0, i); break; }
                }

                inner = Regex.Replace(inner, @"(?<![\w\.])(" + Prim + @")\b\??", x => "Apex" + Names[x.Groups[1].Value]);
                if (Regex.IsMatch(body, @"\bint\??\s+compare\s*\("))
                    Bridge($"Comparator<{inner}>", "int", "compare", $"{inner} a, {inner} b", "a, b");
            }

            if (bridges.Length > 0) edits.Add((open + 1, 0, bridges.ToString()));
        }

        return edits;
    }

    private static string WordBefore(string s, int i)
    {
        var end = SourceScanner.PrevNonSpace(s, i - 1);
        if (end < 0 || !SourceScanner.IsIdent(s[end])) return null;
        var start = end;
        while (start > 0 && SourceScanner.IsIdent(s[start - 1])) start--;
        return s.Substring(start, end - start + 1);
    }

    private static int StatementEnd(string s, int i)
    {
        var depth = 0;
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') { if (--depth < 0) return i; }
            else if (depth == 0 && c is ';' or ',') return i;
        }

        return -1;
    }

    private static List<(int, int)> Split(string s, int start, int end)
    {
        var parts = new List<(int, int)>();
        if (string.IsNullOrWhiteSpace(s.Substring(start, end - start))) return parts;
        var depth = 0;
        var generic = 0;
        var from = start;
        for (var i = start; i < end; i++)
        {
            var c = s[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == '<' && depth == 0 && i > 0 && SourceScanner.IsIdent(s[i - 1]) &&
                     Regex.IsMatch(s.Substring(i, Math.Min(200, end - i)), @"^<[\w\.<>,\?\[\] ]+>")) generic++;
            else if (c == '>' && depth == 0 && generic > 0) generic--;
            else if (c == ',' && depth == 0 && generic == 0)
            {
                parts.Add((from, i));
                from = i + 1;
            }
        }

        parts.Add((from, end));
        return parts;
    }
}
