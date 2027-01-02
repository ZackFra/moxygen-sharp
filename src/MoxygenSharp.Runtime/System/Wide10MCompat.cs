using System.Text.RegularExpressions;

namespace Apex.System;

// Language and standard library behavior observed on a Salesforce org.
public static class Wide10MCompat
{
    public static double Divide(double a, double b) => b == 0 ? throw new MathException("Divide by 0") : a / b;

    internal static bool Modified(global::System.Exception e) =>
        e is InvalidOperationException && e.Message.StartsWith("Collection was modified", StringComparison.Ordinal);

    public static global::System.Exception Reported(global::System.Exception e) => Modified(e) ? new FinalException(ModifiedMessage) : e;

    internal const string ModifiedMessage = "Cannot modify a collection while it is being iterated.";

    internal static StringException RegexError(string pattern, ArgumentException e)
    {
        if (e is not RegexParseException p || pattern == null) return null;
        var at = global::System.Math.Clamp(p.Offset - 1, 0, pattern.Length);
        var last = global::System.Math.Max(0, pattern.Length - 1);
        var (text, index) = p.Error switch
        {
            RegexParseError.InsufficientClosingParentheses => ("Unclosed group", pattern.Length),
            RegexParseError.UnterminatedBracket => ("Unclosed character class", last),
            RegexParseError.InsufficientOpeningParentheses => ("Unmatched closing ')'", -1),
            RegexParseError.ReversedQuantifierRange => ("Illegal repetition range", at),
            RegexParseError.UnescapedEndingBackslash => ("Unescaped trailing backslash", pattern.Length),
            RegexParseError.ReversedCharacterRange => ("Illegal character range", at),
            _ => ((string)null, -1)
        };
        if (text == null) return null;
        if (index < 0) return new StringException($"Invalid regex: {text}\n{pattern}");
        return new StringException($"Invalid regex: {text} near index {index}\n{pattern}" + (index < pattern.Length ? "\n" + new string(' ', index) + "^" : ""));
    }

    // ---------- JSON syntax errors ----------

    private sealed class Stop : global::System.Exception
    {
        public Stop(string m) : base(m) { }
    }

    private sealed class Scan
    {
        private readonly string s;
        private int i;
        private int depth;
        public Scan(string s) { this.s = s; }

        private void Ws() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private string Where(int pos, bool top)
        {
            int line = 1, col = 1;
            for (var k = 0; k < pos && k < s.Length; k++) { if (s[k] == '\n') { line++; col = 1; } else col++; }
            return top ? $"at input location [{line},{col + 1}]" : $"at [line:{line}, column:{col + 1}]";
        }

        private Stop Bad(string why, bool top = false) =>
            i >= s.Length ? new Stop(null) : new Stop($"Unexpected character ('{s[i]}' (code {(int)s[i]})): {why} {Where(i, top)}");

        public void Run() { Ws(); Value(true); }

        private void Value(bool top)
        {
            if (i >= s.Length || ++depth > 200) throw new Stop(null);
            var c = s[i];
            if (c == '{')
            {
                i++; Ws();
                if (i < s.Length && s[i] == '}') { i++; depth--; return; }
                while (true)
                {
                    Ws();
                    if (i >= s.Length || s[i] != '"') throw Bad("was expecting double-quote to start field name");
                    Str(); Ws();
                    if (i >= s.Length || s[i] != ':') throw Bad("was expecting a colon to separate field name and value");
                    i++; Ws(); Value(false); Ws();
                    if (i < s.Length && s[i] == '}') { i++; break; }
                    if (i >= s.Length || s[i] != ',') throw Bad("was expecting comma to separate OBJECT entries");
                    i++;
                }
            }
            else if (c == '[')
            {
                i++; Ws();
                if (i < s.Length && s[i] == ']') { i++; depth--; return; }
                while (true)
                {
                    Ws(); Value(false); Ws();
                    if (i < s.Length && s[i] == ']') { i++; break; }
                    if (i >= s.Length || s[i] != ',') throw Bad("was expecting comma to separate ARRAY entries");
                    i++;
                }
            }
            else if (c == '"') Str();
            else if (c == '-' || char.IsAsciiDigit(c))
            {
                var m = Number.Match(s, i);
                if (!m.Success) throw new Stop(null);
                if (!top && m.Value.TrimStart('-') == "0" && i + m.Length < s.Length && char.IsAsciiDigit(s[i + m.Length])) throw new Stop($"Invalid numeric value: Leading zeroes not allowed {Where(i + m.Length - 1, false)}");
                i += m.Length;
            }
            else if (c is 't' or 'f' or 'n')
            {
                var start = i;
                while (i < s.Length && char.IsLetterOrDigit(s[i])) i++;
                var word = s[start..i];
                if (word is not ("true" or "false" or "null"))
                    throw new Stop(i >= s.Length && word.Length < 2 ? null : $"Unrecognized token '{word}': was expecting {Where(i - 1, top)}");
            }
            else throw Bad(top ? "expected a valid value (number, String, array, object, 'true', 'false' or 'null')" : "expected a value", top);
            depth--;
        }

        private void Str()
        {
            i++;
            while (i < s.Length && s[i] != '"') i += s[i] == '\\' ? 2 : 1;
            if (i >= s.Length) throw new Stop(null);
            i++;
        }
    }

    private static readonly Regex Number = new(@"\G-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?", RegexOptions.Compiled);

    internal static string JsonError(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { new Scan(json).Run(); }
        catch (Stop e) { return e.Message.StartsWith("Exception of type", StringComparison.Ordinal) ? null : e.Message; }
        return null;
    }
}

public partial class List<T>
{
    // Replacing an element while iterating is allowed in Apex; adding or removing one is not.
    public new Enumerator GetEnumerator() => new(this);

    public new struct Enumerator : IEnumerator<T>
    {
        private readonly List<T> list;
        private readonly int count;
        private readonly int changes;
        private int index;
        internal Enumerator(List<T> list) { this.list = list; count = list.Count; changes = list.Changes; index = -1; }
        public bool MoveNext()
        {
            if (list.Count != count || list.Changes != changes) throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");
            return ++index < count;
        }
        public T Current => list.origins != null && (uint)index < (uint)list.Count ? list.LoopRead(index) : list[index];
        object global::System.Collections.IEnumerator.Current => Current;
        public void Reset() => index = -1;
        public void Dispose() { }
    }
}
