using System.Text;
using System.Text.RegularExpressions;

namespace Apex.System;

// Salesforce wording for JSON input that ends early.
internal sealed class Wide15AJsonEnd
{
    private sealed class Stop : global::System.Exception
    {
        public readonly string Text;
        public Stop(string t) { Text = t; }
    }

    private static readonly Regex Number = new(@"\G-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?", RegexOptions.Compiled);
    private readonly string s;
    private int i, depth;
    private bool lone;
    private readonly global::System.Collections.Generic.Stack<(char Close, int Keep)> open = new();
    public string Message;
    public string Repaired;
    public bool CutNumber;

    private Wide15AJsonEnd(string s) { this.s = s; }

    public static Wide15AJsonEnd Scan(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        var p = new Wide15AJsonEnd(json);
        try { p.Ws(); p.Value(true); return null; }
        catch (Stop e)
        {
            if (e.Text == null) return null;
            p.Message = e.Text;
            if (p.open.Count > 0)
            {
                var sb = new StringBuilder(json, 0, p.open.Peek().Keep, json.Length + p.open.Count);
                foreach (var (c, _) in p.open) sb.Append(c);
                p.Repaired = sb.ToString();
            }
            return p;
        }
    }

    private void Ws() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
    private bool End => i >= s.Length;

    // The org counts the characters of the last line twice, or three times after a bare value.
    private string At(int times = 2, bool top = false)
    {
        var nl = s.LastIndexOf('\n');
        var line = s.Count(c => c == '\n') + 1;
        var start = nl + 1;
        var col = times * (s.Length - start) + (times - 1) * start + 1;
        return top ? $"at input location [{line},{col}]" : $"at [line:{line}, column:{col}]";
    }

    private string Close(string kind, int times = 2) => "Unexpected end-of-input: expected close marker for " + kind + " (from " + At(times)[3..];
    private Stop Between(string kind) => new(End ? $"Unexpected end-of-input within/between {kind} entries {At()}" : null);
    private static Stop Other => new(null);

    private void Keep() { var (c, _) = open.Pop(); open.Push((c, i)); }

    // Returns true when the value is a bare scalar that touches the end of input.
    private bool Value(bool top)
    {
        if (End || ++depth > 200) throw Other;
        var c = s[i];
        var bare = false;
        if (c is '{' or '[')
        {
            var obj = c == '{';
            var kind = obj ? "OBJECT" : "ARRAY";
            var close = obj ? '}' : ']';
            i++;
            open.Push((close, i));
            Ws();
            if (End) throw new Stop(Close(kind));
            if (s[i] == close) i++;
            else while (true)
            {
                Ws();
                if (End) throw Between(kind);
                if (obj)
                {
                    if (s[i] != '"') throw Other;
                    Str("Unexpected end-of-input: was expecting closing '\"' for name " + At());
                    Ws();
                    if (End || s[i] != ':') throw Between(kind);
                    i++; Ws();
                    if (End) throw Between(kind);
                }
                var b = Value(false);
                Keep();
                Ws();
                if (End) throw new Stop(Close(kind, b ? (lone ? 4 : 3) : 2));
                if (s[i] == close) { i++; break; }
                if (s[i] != ',') throw Other;
                i++;
            }
            open.Pop();
        }
        else if (c == '"') Str("Unexpected end-of-input: was expecting closing quote for a string value " + At(2, top));
        else if (c == '-' || char.IsAsciiDigit(c))
        {
            var m = Number.Match(s, i);
            if (!m.Success)
            {
                if (i == s.Length - 1) throw new Stop("Unexpected end-of-inputNo digit following minus sign " + At(2, top));
                throw Other;
            }
            i += m.Length;
            var rest = s[i..];
            var hasDot = m.Value.Contains('.');
            var hasExp = m.Value.IndexOfAny(new[] { 'e', 'E' }) >= 0;
            if (rest == "." && !hasDot && !hasExp)
            { CutNumber = true; throw new Stop("Unexpected character ('.' (code 46)) in numeric value: Decimal point not followed by a digit " + At(2, top)); }
            if (rest is "e" or "E" or "e+" or "e-" or "E+" or "E-" && !hasExp)
            { CutNumber = true; throw new Stop("Unexpected end-of-inputexpected a digit for number exponent " + At(2, top)); }
            bare = End;
            lone = End && m.Value == "0";
        }
        else if (c is 't' or 'f' or 'n')
        {
            var start = i;
            while (i < s.Length && char.IsLetterOrDigit(s[i])) i++;
            var word = s[start..i];
            if (word is not ("true" or "false" or "null"))
            {
                var full = c == 't' ? "true" : c == 'f' ? "false" : "null";
                if (End && full.StartsWith(word, StringComparison.Ordinal)) throw new Stop("Unexpected end-of-input in a value " + At(2, top));
                throw Other;
            }
            bare = End;
        }
        else throw Other;
        depth--;
        return bare;
    }

    private void Str(string cut)
    {
        i++;
        while (i < s.Length && s[i] != '"') i += s[i] == '\\' ? 2 : 1;
        if (i >= s.Length) throw new Stop(cut);
        i++;
    }
}
