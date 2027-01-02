using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Apex.System;

// Standard library behavior observed on a Salesforce org.
public static class OrgCCompat
{
    // java.lang.String.trim strips every character up to U+0020 and nothing else.
    internal static string Trim(string value)
    {
        if (value == null) return null;
        int start = 0, end = value.Length;
        while (start < end && value[start] <= ' ') start++;
        while (end > start && value[end - 1] <= ' ') end--;
        return start == 0 && end == value.Length ? value : value.Substring(start, end - start);
    }

    internal static string EscapeXml(string value) => (value ?? string.Empty)
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");

    internal static int Precision(decimal value)
    {
        var bits = decimal.GetBits(value);
        var unscaled = new global::System.Numerics.BigInteger((uint)bits[2]) << 64 | new global::System.Numerics.BigInteger((uint)bits[1]) << 32 | (uint)bits[0];
        return unscaled.ToString(CultureInfo.InvariantCulture).Length;
    }

    internal static object Whole(object value) => ApexBoxing.Unbox(value) switch
    {
        decimal m => decimal.Truncate(m),
        double d => global::System.Math.Truncate(d),
        float f => global::System.MathF.Truncate(f),
        _ => value
    };

    internal static byte[] FromHex(string input)
    {
        input ??= string.Empty;
        if (input.Length % 2 != 0)
            throw new InvalidParameterValueException("input string must be an even number of characters long, but was " + input.Length);
        for (var i = 0; i < input.Length; i++)
            if (!char.IsAsciiHexDigit(input[i]))
                throw new InvalidParameterValueException("Illegal hexadecimal character " + input[i] + " at index " + i);
        return Convert.FromHexString(input);
    }

    internal static string Quote(string value) => @"\Q" + (value ?? string.Empty).Replace(@"\E", @"\E\\E\Q") + @"\E";

    // .NET has no \Q...\E quoting, so each quoted character is escaped on its own.
    internal static string Unquote(string pattern)
    {
        if (pattern == null || !pattern.Contains(@"\Q")) return pattern;
        var sb = new StringBuilder(pattern.Length + 16);
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c != '\\' || i + 1 >= pattern.Length) { sb.Append(c); continue; }
            if (pattern[i + 1] != 'Q') { sb.Append(c).Append(pattern[++i]); continue; }
            var end = pattern.IndexOf(@"\E", i + 2, StringComparison.Ordinal);
            var stop = end < 0 ? pattern.Length : end;
            for (var j = i + 2; j < stop; j++)
            {
                var q = pattern[j];
                if (char.IsAsciiLetterOrDigit(q) || q > 127) sb.Append(q);
                else if (q == '_' || q < 32 || q == 127 || q == ' ') sb.Append(@"\u").Append(((int)q).ToString("X4"));
                else sb.Append('\\').Append(q);
            }
            i = end < 0 ? pattern.Length : end + 1;
        }
        return sb.ToString();
    }

    private static readonly Regex EndAnchor = new(@"(?<!\\)(?:\\\\)*(?:\$|\\[zZ])", RegexOptions.Compiled);
    private static readonly Regex Greedy = new(@"(?<!\\)(?:[*+]|\{\d+,\})", RegexOptions.Compiled);

    internal static bool EndsAnchored(string pattern) => EndAnchor.IsMatch(pattern);
    internal static bool CanExtend(string pattern) => Greedy.IsMatch(pattern);

    // Date.format() uses the short US form.
    public static string DateText(Date value) =>
        value == null ? throw new NullPointerException("Attempt to de-reference a null object")
            : Wide17CLocale.DateText(value) ?? value.month().ToString(CultureInfo.InvariantCulture) + "/" + value.day().ToString(CultureInfo.InvariantCulture) + "/" + value.year().ToString(CultureInfo.InvariantCulture);

    public static string CollectionText(object value) =>
        value == null ? throw new NullPointerException("Attempt to de-reference a null object") : ApexText.Format(value);

    public static ApexInteger CastInteger(object value) => ApexBoxing.Unbox(value) switch
    {
        long => throw BadCast("Long", "Integer"),
        decimal => throw BadCast("Decimal", "Integer"),
        double => throw BadCast("Double", "Integer"),
        _ => ApexBoxing.ToInteger(value)
    };

    public static ApexLong CastLong(object value) => ApexBoxing.Unbox(value) switch
    {
        decimal => throw BadCast("Decimal", "Long"),
        double => throw BadCast("Double", "Long"),
        _ => ApexBoxing.ToLong(value)
    };

    private static TypeException BadCast(string from, string to) => new("Invalid conversion from runtime type " + from + " to " + to);
}
