using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Apex widens some types in instanceof checks and casts: a Date is a Datetime,
// and narrower numbers are instances of wider numeric types.
internal static class TypeWideningSupport
{
    private const string Dt = @"(?:(?:global::)?Apex\.System\.)?Datetime";
    private static readonly Regex IsDatetime = new(@"(?<=(?:\w\s+|[)\]]\s*)is\s+)" + Dt + @"\b(?!\s*(?:[\[@A-Za-z_]|\?(?:\s*[)\]>,;.]|\??\s*$)))", RegexOptions.Compiled);
    private static readonly Regex CastDatetime = new(@"\(\s*" + Dt + @"\s*\)\s*(?=[(@A-Za-z_])", RegexOptions.Compiled);
    private static readonly Regex CastString = new(@"(?<!\btypeof\s*)\(string\)\s*(?=[(@A-Za-z_])", RegexOptions.Compiled);
    private static readonly Regex GroupToString = new(@"\)\.ToString\(\)", RegexOptions.Compiled);
    private static readonly Regex IsNumber = new(@"\bApexBoxing\.Plain\((?:[^()]|\([^()]*\))*\)\s*is\s+(long|decimal|double)\b(?!\s*(?:[\[@A-Za-z_]|\?(?:\s*[)\]>,;.]|\??\s*$)))", RegexOptions.Compiled);
    private static readonly Regex ParseDatetime = new(@"(?<![\w.:])(?:(?:global::)?Apex\.System\.)?Datetime\.valueOf(?<gmt>Gmt)?(?=\s*\()", RegexOptions.Compiled);
    private static readonly Regex Ident = new(@"\G(?:global::)?@?[A-Za-z_]\w*", RegexOptions.Compiled);

    private static readonly Regex DoubleMethod = new(@"(?<![\w.<])ApexDouble\s+@?\w+\s*\([^()]*\)\s*\{", RegexOptions.Compiled);
    private static readonly Regex DecimalSource = new(@"ApexParse\.Decimal\(|Decimal\.valueOf\(|ApexBoxing\.ToDecimal\(|\.setScale\(|\.divide\(|\d[mM]\b", RegexOptions.Compiled);

    private static readonly Regex DoubleMath = new(@"(?<![\w.])(?:(?:global::)?Apex\.System\.)?(?:Apex)?Math\.(?:cos|cosh|sin|sinh|tan|tanh|acos|asin|atan|atan2|exp|log|log10|sqrt|cbrt|pow|ceil|floor|rint|random|signum)\s*\(", RegexOptions.Compiled);

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        foreach (var r in results.Where(r => r.Success && File.Exists(r.OutputPath)))
        {
            var code = File.ReadAllText(r.OutputPath);
            var updated = Rewrite(code);
            if (updated != code) File.WriteAllText(r.OutputPath, updated);
        }
    }

    internal static string Rewrite(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int At, int Len, int Order, string Text)>();
        foreach (Match m in IsNumber.Matches(masked))
        {
            var wider = m.Groups[1].Value switch
            {
                "long" => "(long or int)",
                _ => "(decimal or double or long or int)",
            };
            edits.Add((m.Groups[1].Index, m.Groups[1].Length, 0, wider));
        }
        foreach (Match m in ParseDatetime.Matches(masked))
            edits.Add((m.Index, m.Length, 0, "global::Apex.System.ApexDatetimeParse." + (m.Groups["gmt"].Success ? "Gmt" : "Local")));
        foreach (Match m in IsDatetime.Matches(masked))
            edits.Add((m.Index, m.Length, 0, "(global::Apex.System.Datetime or global::Apex.System.Date)"));
        foreach (Match m in CastDatetime.Matches(masked))
        {
            var start = m.Index + m.Length;
            var end = OperandEnd(masked, start);
            if (end < 0) continue;
            edits.Add((m.Index, m.Length, 1, "ApexCast.To<global::Apex.System.Datetime>("));
            edits.Add((end, 0, -1 - m.Index, ")"));
        }
        foreach (Match m in CastString.Matches(masked))
        {
            var start = m.Index + m.Length;
            var end = OperandEnd(masked, start);
            if (end < 0) continue;
            edits.Add((m.Index, m.Length, 1, "ApexCast.ToString("));
            edits.Add((end, 0, -1 - m.Index, ")"));
        }
        // Apex assigns Decimal values to Double targets.
        foreach (Match m in DoubleMethod.Matches(masked))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            foreach (Match r in Regex.Matches(masked.Substring(open, close - open), @"(?<=[;{}):]\s*)return\s+(?=[^;\s])"))
            {
                var start = open + r.Index + r.Length;
                var end = masked.IndexOf(';', start);
                if (end < 0 || end > close) continue;
                var expr = masked.Substring(start, end - start);
                if (!DecimalSource.IsMatch(expr) || expr.Contains("=>") || expr.Contains('{')) continue;
                edits.Add((start, 0, 1, "ApexBoxing.ToDouble("));
                edits.Add((end, 0, -1 - start, ")"));
            }
        }
        // String.valueOf((cond ? a : b)) arrives as (cond ? a : b).ToString().
        foreach (Match m in GroupToString.Matches(masked))
        {
            var open = OpenOf(masked, m.Index);
            if (open < 0) continue;
            var before = SourceScanner.PrevNonSpace(masked, open - 1);
            if (before >= 0 && (char.IsLetterOrDigit(masked[before]) || masked[before] is '_' or '>' or ')' or ']' or '@')) continue;
            var inner = masked.Substring(open + 1, m.Index - open - 1);
            if (!inner.Contains('?') || inner.Contains("=>") || inner.Contains("nameof")) continue;
            edits.Add((open, 0, 1, "global::Apex.System.ApexText.ValueOf"));
            edits.Add((m.Index + 1, m.Length - 1, 0, ""));
        }
        // Math functions return a raw double, which C# cannot combine with a raw decimal.
        // The wrapper type has operators for every numeric operand.
        if (code.Contains("Math.", StringComparison.Ordinal))
            foreach (Match m in DoubleMath.Matches(masked))
            {
                var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
                if (close < 0 || !IsNumericOperand(masked, code, m.Index, close + 1)) continue;
                edits.Add((m.Index, 0, 2, "global::Apex.System.ApexBoxing.ToDouble("));
                edits.Add((close + 1, 0, -1 - m.Index, ")"));
            }
        if (edits.Count == 0) return code;
        var sb = new StringBuilder(code.Length + 128);
        var at = 0;
        foreach (var e in edits.OrderBy(e => e.At).ThenBy(e => e.Order))
        {
            if (e.At < at) continue;
            sb.Append(code, at, e.At - at).Append(e.Text);
            at = e.At + e.Len;
        }
        return sb.Append(code, at, code.Length - at).ToString();
    }

    private static bool IsNumericOperand(string s, string code, int start, int end)
    {
        var b = SourceScanner.PrevNonSpace(s, start - 1);
        var a = SourceScanner.NextNonSpace(s, end);
        if (b < 1 || a >= s.Length - 1) return false;
        char c = s[b], d = s[a];
        if (d is '.' or '[' or '?' or '!') return false;
        // A right-hand * or / binds first, so the operator on the left does not apply to this operand.
        if (d is '*' or '/') return s[a + 1] != '=';
        if (c is '*' or '/') return s[b - 1] != '*';
        var left = c is '+' or '-' && s[b - 1] != c;
        if (left)
        {
            var u = SourceScanner.PrevNonSpace(s, b - 1);
            if (u < 0 || !(char.IsLetterOrDigit(s[u]) || s[u] is '_' or ')' or ']')) return false;
        }
        var right = d is '+' or '-' && s[a + 1] != d && s[a + 1] != '=';
        if ((left && c == '+') || (right && d == '+'))
        {
            var from = s.LastIndexOfAny(new[] { ';', '{', '}' }, b) + 1;
            var to = s.IndexOf(';', a);
            if (to < 0 || code.IndexOf('"', from, to - from) >= 0) return false;
        }
        return left || right;
    }

    private static int OpenOf(string s, int close)
    {
        var depth = 0;
        for (var i = close; i >= 0; i--)
        {
            if (s[i] == ')') depth++;
            else if (s[i] == '(' && --depth == 0) return i;
        }
        return -1;
    }

    private static int OperandEnd(string s, int i)
    {
        int end;
        if (s[i] == '(')
        {
            end = SourceScanner.FindClose(s, i) + 1;
            if (end > 0 && Wide23CCompat.InnerCast(s, i, end) is var inner and > 0)
                return s[inner] == '\u0001' ? Wide23CCompat.LiteralEnd(s, inner) : OperandEnd(s, inner);
        }
        else
        {
            var m = Ident.Match(s, i);
            if (!m.Success || m.Value is "new" or "await") return -1;
            end = i + m.Length;
        }
        if (end <= 0) return -1;
        while (end < s.Length)
        {
            var c = s[end];
            if (char.IsWhiteSpace(c))
            {
                var n = SourceScanner.NextNonSpace(s, end);
                if (n >= s.Length || s[n] != '(' || s[end - 1] == ')') break;
                end = n;
                c = s[end];
            }

            if (c is '(' or '[')
            {
                var close = SourceScanner.FindClose(s, end);
                if (close < 0) return -1;
                end = close + 1;
            }
            else if (c == '.')
            {
                var m = Ident.Match(s, end + 1);
                if (!m.Success) return -1;
                end = m.Index + m.Length;
            }
            else if (c == '<' || (c == '?' && end + 1 < s.Length && s[end + 1] is '.' or '[')) return -1;
            else break;
        }
        return end;
    }
}
