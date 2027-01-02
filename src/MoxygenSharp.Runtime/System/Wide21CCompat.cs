using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Apex.System;

// String, date and numeric behavior observed on a Salesforce org.
public static class Wide21CCompat
{
    // ---------- strings ----------

    internal static bool AllLower(string v) => v.Length > 0 && v.All(c => char.IsLower(c) || c is >= '\u02b0' and <= '\u02b8' or >= '\u02c0' and <= '\u02c1' or >= '\u02e0' and <= '\u02e4');
    internal static bool AllUpper(string v) => v.Length > 0 && v.All(char.IsUpper);

    // java.lang.String.compareTo reports the length difference when one string prefixes the other.
    internal static int Compare(string a, string b)
    {
        var n = global::System.Math.Min(a.Length, b.Length);
        for (var i = 0; i < n; i++)
            if (a[i] != b[i]) return a[i] - b[i];
        return a.Length - b.Length;
    }

    internal static bool Space(char c) => c is >= '\u001c' and <= '\u001f' || char.IsWhiteSpace(c) && c is not ('\u00a0' or '\u2007' or '\u202f' or '\u0085');

    internal static string DeleteSpace(string v) => v.Any(Space) ? string.Concat(v.Where(c => !Space(c))) : v;

    private static char Low(char c) => c == '\u0130' ? 'i' : char.ToLowerInvariant(c);

    private static char Title(char c) => c switch
    {
        >= '\u01c4' and <= '\u01c6' => '\u01c5',
        >= '\u01c7' and <= '\u01c9' => '\u01c8',
        >= '\u01ca' and <= '\u01cc' => '\u01cb',
        >= '\u01f1' and <= '\u01f3' => '\u01f2',
        _ => Upper(c)
    };

    private static char Upper(char c) => c is >= '\u1f80' and <= '\u1faf' or '\u1fb3' or '\u1fc3' or '\u1ff3' ? (char)(c + (c < '\u1fb0' ? 8 : 9)) : char.ToUpperInvariant(c);

    private static bool Titlecase(char c) => CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.TitlecaseLetter;

    internal static string Capitalize(string v) => v.Length == 0 ? v : Title(v[0]) + v.Substring(1);
    internal static string Uncapitalize(string v) => v.Length == 0 ? v : Low(v[0]) + v.Substring(1);

    internal static string SwapCase(string v)
    {
        var a = v.ToCharArray();
        for (var i = 0; i < a.Length; i++)
        {
            var c = a[i];
            a[i] = char.IsUpper(c) || Titlecase(c) ? Low(c) : char.IsLower(c) ? Upper(c) : c;
        }
        return new string(a);
    }

    private static bool Cased(char c) => char.IsUpper(c) || char.IsLower(c) || Titlecase(c);

    internal static string Lower(string v)
    {
        var low = v.ToLowerInvariant();
        if (v.IndexOfAny(Special) < 0) return low;
        var a = low.ToCharArray();
        for (var i = 0; i < a.Length; i++)
        {
            if (v[i] == '\u0130') a[i] = 'i';
            else if (v[i] == '\u03a3' && FinalSigma(v, i)) a[i] = '\u03c2';
        }
        return new string(a);
    }
    private static readonly char[] Special = { '\u0130', '\u03a3' };

    private static int Step(string v, int i, int d)
    {
        i += d;
        while (i >= 0 && i < v.Length)
        {
            var c = v[i];
            if (CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark) i += d;
            else if (c is '-' or '\'' or '.' && i + d >= 0 && i + d < v.Length && char.IsLetterOrDigit(v[i + d])) i += d;
            else break;
        }
        return i;
    }

    // A capital sigma at the end of a word that holds an earlier cased letter becomes final.
    private static bool FinalSigma(string v, int at)
    {
        var i = Step(v, at, 1);
        while (i < v.Length && char.IsLetterOrDigit(v[i])) { if (Cased(v[i])) return false; i = Step(v, i, 1); }
        i = Step(v, at, -1);
        while (i >= 0 && char.IsLetterOrDigit(v[i])) { if (Cased(v[i])) return true; i = Step(v, i, -1); }
        return false;
    }

    private static bool Edge(char c) => c <= ' ' || c == '\u00a0' || Space(c);

    internal static string Normalize(string v)
    {
        int a = 0, b = v.Length;
        while (a < b && Edge(v[a])) a++;
        while (b > a && Edge(v[b - 1])) b--;
        var sb = new StringBuilder(b - a);
        var gap = false;
        for (var i = a; i < b; i++)
        {
            var c = v[i];
            if (Space(c)) { if (!gap) sb.Append(' '); gap = true; }
            else { sb.Append(c == '\u00a0' ? ' ' : c); gap = false; }
        }
        return sb.ToString();
    }

    internal static bool HasSpace(string v) => v.Any(Space);

    // ---------- dates ----------

    internal static string Year(int year) => year.ToString("0000", CultureInfo.InvariantCulture);

    internal static string Checked(string pattern)
    {
        if (pattern != null && (pattern.Length - pattern.Replace("'", "").Length) % 2 == 1) throw new StringException("Unrecognized format: " + pattern);
        return pattern;
    }

    internal static Time Shift(Time t, long ms)
    {
        const long day = 86400000;
        var total = ((((t.Hour * 60L) + t.Minute) * 60 + t.Second) * 1000 + t.Millisecond + ms) % day;
        if (total < 0) total += day;
        return new Time((int)(total / 3600000), (int)(total / 60000 % 60), (int)(total / 1000 % 60), (int)(total % 1000));
    }

    // ---------- collections ----------

    private sealed class LiveList<T> : IEnumerable<T>
    {
        public List<T> Items;
        public IEnumerator<T> GetEnumerator() => Items.GetEnumerator();
        global::System.Collections.IEnumerator global::System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal static IEnumerable<T> Live<T>(List<T> items) => new LiveList<T> { Items = items };

    // Explicit collection hashes use the Java hash of each element.
    internal static int ElementHash(object v, int shift = 0)
    {
        switch (v)
        {
            case bool or double or Date: return Wide9MCompat.Hash(v);
            case ID id: return Apex.ApexSharp.Extensions.StringExtensions.hashCode(id.ToString());
            case decimal m:
                var bits = decimal.GetBits(m);
                var u = (new global::System.Numerics.BigInteger((uint)bits[2]) << 64) | (new global::System.Numerics.BigInteger((uint)bits[1]) << 32) | (uint)bits[0];
                var h = 0;
                for (var i = u.GetByteCount(true) - 1 - (u.GetByteCount(true) - 1) % 4; i >= 0; i -= 4)
                    h = unchecked(31 * h + (int)(uint)((u >> (8 * i)) & uint.MaxValue));
                return unchecked(31 * (m < 0 ? -h : h) + m.Scale + shift);
        }
        return ApexHash.Of(v);
    }

    // ---------- numbers ----------

    // Apex evaluates Double arithmetic with a fractional literal as Decimal arithmetic.
    public static decimal Dec(ApexDouble v) => Dec(ApexDouble.V(v));
    public static decimal Dec(double v) => DoubleDecimal.From(v);
    public static double Dbl(decimal v) => (double)v;

    internal static bool? Same(object a, object b)
    {
        var x = a is double l && !double.IsFinite(l);
        var y = b is double r && !double.IsFinite(r);
        if (!x && !y) return null;
        if (a is decimal || b is decimal) Wide19CCompat.CheckFinite((double)(x ? a : b));
        if (a is not (int or long or double or decimal) || b is not (int or long or double or decimal)) return null;
        return a is double p && b is double q && p.Equals(q);
    }

    internal static string ZoneName(string id) => id switch
    {
        "EST" => "Eastern Standard Time",
        "MST" or "America/Hermosillo" or "America/Mazatlan" => "Mountain Standard Time",
        "HST" => "Hawaii Standard Time",
        "Pacific/Kiritimati" => "Line Is. Time",
        _ => null
    };

    private static readonly Regex LongDigits = new("[0-9]{19}", RegexOptions.Compiled);

    // Untyped JSON integers must fit in a Long.
    internal static string Json(string json)
    {
        if (json == null || json.Length < 19 || !LongDigits.IsMatch(json)) return json;
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json, Wide6ECompat.JsonOptions); }
        catch (JsonException) { return json; }
        using (doc)
        {
            if (TooBig(doc.RootElement) is { } n)
                throw new JSONException("For input string: \"" + n + "\"" + (doc.RootElement.ValueKind == JsonValueKind.Number ? "" : Where(json, n)));
        }
        return json;
    }

    private static string TooBig(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var x in e.EnumerateArray()) if (TooBig(x) is { } a) return a;
                return null;
            case JsonValueKind.Object:
                foreach (var x in e.EnumerateObject()) if (TooBig(x.Value) is { } o) return o;
                return null;
            case JsonValueKind.Number:
                if (e.TryGetInt64(out _)) return null;
                var t = e.GetRawText();
                return t.IndexOfAny(Fraction) < 0 ? t : null;
        }
        return null;
    }
    private static string Where(string json, string n)
    {
        var at = global::System.Math.Max(0, json.IndexOf(n, StringComparison.Ordinal));
        // The org reports the position after the previous value or opening bracket.
        while (at > 0 && (char.IsWhiteSpace(json[at - 1]) || json[at - 1] == ',')) at--;
        if (at > 0 && json[at - 1] == ':')
        {
            at = json.LastIndexOf('"', at - 1);
            at = at > 0 ? json.LastIndexOf('"', at - 1) : 0;
            while (at > 0 && (char.IsWhiteSpace(json[at - 1]) || json[at - 1] == ',')) at--;
        }
        at = global::System.Math.Max(at, 0);
        var nl = at > 0 ? json.LastIndexOf('\n', at - 1) : -1;
        var line = json.Take(at).Count(c => c == '\n') + 1;
        return $" at [line:{line}, column:{at - nl}]";
    }

    private static readonly char[] Fraction = { '.', 'e', 'E' };
}

public static partial class ApexValueExtensions
{
    public static decimal setScale(this ApexDecimal value, ApexInteger scale) => setScale(value, Wide19CCompat.A(scale));
    public static decimal setScale(this ApexDecimal value, ApexInteger scale, RoundingMode mode) => setScale(value, Wide19CCompat.A(scale), mode);
    public static decimal pow(this ApexDecimal value, ApexInteger exponent) => pow(value, Wide19CCompat.A(exponent));
}

public sealed partial class Date
{
    public static bool isLeapYear(ApexInteger p0) => isLeapYear(Wide19CCompat.A(p0));
}

public static partial class Wide15ADecimal
{
    public static ApexDecimal SetScale(ApexDecimal value, ApexInteger scale) => SetScale(value, Wide19CCompat.A(scale));
    public static ApexDecimal SetScale(ApexDecimal value, ApexInteger scale, RoundingMode mode) => SetScale(value, Wide19CCompat.A(scale), mode);
    public static ApexDecimal Pow(ApexDecimal value, ApexInteger exponent) => Pow(value, Wide19CCompat.A(exponent));
}
