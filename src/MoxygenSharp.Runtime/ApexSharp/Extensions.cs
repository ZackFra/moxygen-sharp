using Apex.System;

namespace Apex.ApexSharp.Extensions;

public static partial class StringExtensions
{
    public static string trim(this string value) => global::Apex.System.OrgCCompat.Trim(value);
    public static string toLowerCase(this string value) => value?.ToLowerInvariant();
    public static string toUpperCase(this string value) => value?.ToUpperInvariant();
    public static bool contains(this string value, string other) => value != null && other != null && value.Contains(other);
    public static bool containsIgnoreCase(this string value, string other) => value != null && other != null && value.IndexOf(other, StringComparison.OrdinalIgnoreCase) >= 0;
    public static bool startsWith(this string value, string other) => value != null && other != null && value.StartsWith(other, StringComparison.Ordinal);
    public static bool endsWith(this string value, string other) => value != null && other != null && value.EndsWith(other, StringComparison.Ordinal);
    public static bool equals(this string value, string other) => string.Equals(value, other);
    public static bool equalsIgnoreCase(this string value, string other) => string.Equals(value, other, StringComparison.OrdinalIgnoreCase);
    public static int length(this string value) => value?.Length ?? 0;
    public static string substring(this string value, int start)
    {
        if (value == null) throw new NullPointerException();
        if (start < 0 || start > value.Length) throw new StringException("Starting position out of bounds: " + start);
        return value.Substring(start);
    }

    public static string substring(this string value, int start, int end)
    {
        if (value == null) throw new NullPointerException();
        if (start < 0 || start > value.Length) throw new StringException("Starting position out of bounds: " + start);
        if (end < start || end > value.Length) throw new StringException("Ending position out of bounds: " + end);
        return value.Substring(start, end - start);
    }
    public static string subString(this string value, int start) => substring(value, start);
    public static string subString(this string value, int start, int end) => substring(value, start, end);
    public static bool isAlpha(this string value) => !string.IsNullOrEmpty(value) && value.All(char.IsLetter);
    public static bool isAlphanumeric(this string value) => !string.IsNullOrEmpty(value) && value.All(char.IsLetterOrDigit);
    public static bool isNumeric(this string value) => double.TryParse(value, out _);
    public static bool isWhitespace(this string value) => string.IsNullOrWhiteSpace(value);
    public static string valueOf(this string value) => value;

    public static int indexOf(this string value, string other) => value.IndexOf(other, StringComparison.Ordinal);
    public static int indexOf(this string value, string other, int start)
    {
        if (value == null) throw new NullPointerException();
        if (other == null) throw new NullPointerException();
        if (start < 0) start = 0;
        if (start > value.Length) return -1;
        return value.IndexOf(other, start, StringComparison.Ordinal);
    }
    public static int indexOfIgnoreCase(this string value, string other) => indexOfIgnoreCase(value, other, 0);
    public static int indexOfIgnoreCase(this string value, string other, int start)
    {
        if (value == null || other == null) return -1;
        if (start < 0) start = 0;
        if (start > value.Length) return -1;
        return value.IndexOf(other, start, StringComparison.OrdinalIgnoreCase);
    }
    public static int lastIndexOf(this string value, string other)
    {
        if (value == null) throw new NullPointerException();
        if (other == null) throw new NullPointerException();
        return value.LastIndexOf(other, StringComparison.Ordinal);
    }
    public static int lastIndexOf(this string value, string other, int start)
    {
        if (value == null) throw new NullPointerException();
        if (other == null) throw new NullPointerException();
        return global::Apex.System.Wide6ECompat.LastIndexOf(value, other, start, StringComparison.Ordinal);
    }
    public static int lastIndexOfIgnoreCase(this string value, string other) => lastIndexOfIgnoreCase(value, other, value?.Length ?? 0);
    public static int lastIndexOfIgnoreCase(this string value, string other, int start)
    {
        if (value == null || other == null) return -1;
        return global::Apex.System.Wide6ECompat.LastIndexOf(value, other, start, StringComparison.OrdinalIgnoreCase);
    }
    public static string replace(this string value, string oldValue, string newValue) => oldValue is { Length: 0 } && newValue != null ? global::Apex.System.Wide6ECompat.ReplaceEmpty(value, newValue) : value.Replace(oldValue, newValue);
    public static string replaceAll(this string value, string pattern, string replacement) => global::System.Text.RegularExpressions.Regex.Replace(value, Apex.System.JavaRegexClasses.Translate(pattern), replacement);
    public static string replaceFirst(this string value, string pattern, string replacement)
    {
        if (value == null) throw new NullPointerException();
        return new global::System.Text.RegularExpressions.Regex(Apex.System.JavaRegexClasses.Translate(pattern)).Replace(value, replacement ?? string.Empty, 1);
    }
    public static Apex.System.List<string> split(this string value, string pattern)
    {
        if (value != null && pattern is { Length: 1 } && (pattern[0] is ':' or ',' or ';' or ' ' or '_' or '/' or '-' or '=' or '@' || char.IsAsciiLetterOrDigit(pattern[0])))
            return new(value.Split(pattern[0]));
        return new(global::System.Text.RegularExpressions.Regex.Split(value, Apex.System.JavaRegexClasses.Translate(pattern)));
    }
    public static Apex.System.List<string> split(this string value, string pattern, int limit)
    {
        if (value == null) throw new NullPointerException();
        if (limit <= 0)
        {
            return split(value, pattern);
        }

        var regex = new global::System.Text.RegularExpressions.Regex(Apex.System.JavaRegexClasses.Translate(pattern));
        var parts = new Apex.System.List<string>();
        var start = 0;
        var matches = regex.Matches(value);
        var taken = 0;
        foreach (global::System.Text.RegularExpressions.Match match in matches)
        {
            if (taken >= limit - 1)
            {
                break;
            }

            parts.add(value.Substring(start, match.Index - start));
            start = match.Index + match.Length;
            taken++;
        }

        parts.add(value.Substring(start));
        return parts;
    }
    public static string left(this string value, int length) => value == null ? null : value.Substring(0, global::System.Math.Clamp(length, 0, value.Length));
    public static string right(this string value, int length) => value == null ? null : value.Substring(value.Length - global::System.Math.Clamp(length, 0, value.Length));
    public static string substringAfter(this string value, string token)
    {
        var idx = value.IndexOf(token, StringComparison.Ordinal);
        return idx < 0 ? string.Empty : value.Substring(idx + token.Length);
    }
    public static string substringBefore(this string value, string token)
    {
        var idx = value.IndexOf(token, StringComparison.Ordinal);
        return idx < 0 ? value : value.Substring(0, idx);
    }
    public static string substringAfterLast(this string value, string token)
    {
        var idx = value.LastIndexOf(token, StringComparison.Ordinal);
        return idx < 0 ? string.Empty : value.Substring(idx + token.Length);
    }
    public static string substringBeforeLast(this string value, string token)
    {
        var idx = value.LastIndexOf(token, StringComparison.Ordinal);
        return idx < 0 ? value : value.Substring(0, idx);
    }
    public static bool isBlank(this string value) => string.IsNullOrWhiteSpace(value);
    public static bool isEmpty(this string value)
    {
        if (value == null) throw new NullPointerException();
        return value.Length == 0;
    }
    public static bool isNotBlank(this string value) => !isBlank(value);
    public static bool isNotEmpty(this string value) => !isEmpty(value);
    public static string deleteWhitespace(this string value) => string.Concat((value ?? string.Empty).Where(c => !char.IsWhiteSpace(c)));
    public static string normalizeSpace(this string value) => string.Join(" ", (value ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
    public static string capitalize(this string value) => string.IsNullOrEmpty(value) ? value : char.ToUpper(value[0]) + value.Substring(1);
    public static string remove(this string value, string token) => value.Replace(token, string.Empty);
    public static string removeStart(this string value, string token) => value.StartsWith(token, StringComparison.Ordinal) ? value.Substring(token.Length) : value;
    public static string removeEnd(this string value, string token) => value.EndsWith(token, StringComparison.Ordinal) ? value.Substring(0, value.Length - token.Length) : value;
    public static string abbreviate(this string value, int max) => StdlibStringExtensions.Abbreviate(value, max, 0);
    public static int compareTo(this string value, string other) => string.CompareOrdinal(value, other);
    public static int compareToIgnoreCase(this string value, string other) => string.Compare(value, other, StringComparison.OrdinalIgnoreCase);
    public static string leftPad(this string value, int length) => leftPad(value, length, " ");
    public static string leftPad(this string value, int length, string pad)
    {
        value ??= string.Empty;
        if (length <= value.Length) return value;
        pad = string.IsNullOrEmpty(pad) ? " " : pad;
        var builder = new global::System.Text.StringBuilder();
        while (builder.Length + value.Length < length) builder.Append(pad);
        var padded = builder.ToString();
        var extra = padded.Length + value.Length - length;
        if (extra > 0) padded = padded.Substring(0, padded.Length - extra);
        return padded + value;
    }
    public static string escapeHtml4(this string value) => EscapeHtml(value);
    public static string escapeHtml3(this string value) => EscapeHtml(value);
    public static string unescapeHtml4(this string value) => global::Apex.System.Wide4AHtml.Unescape(value, true);
    public static string unescapeHtml3(this string value) => global::Apex.System.Wide4AHtml.Unescape(value, false);
    public static string escapeXml(this string value) => global::Apex.System.OrgCCompat.EscapeXml(value);
    public static string unescapeXml(this string value) => UnescapeHtml(value?.Replace("&apos;", "'"));
    public static string escapeCsv(this string value)
    {
        if (value == null) return null;
        return value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
    }
    public static string unescapeCsv(this string value)
    {
        if (value != null && value.Length >= 2 && value.StartsWith("\"") && value.EndsWith("\""))
        {
            return value.Substring(1, value.Length - 2).Replace("\"\"", "\"");
        }

        return value;
    }
    public static string escapeEcmaScript(this string value) => (value ?? string.Empty).Replace("\\", "\\\\").Replace("'", "\\'").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
    public static int countMatches(this string value, string token) => string.IsNullOrEmpty(value) || string.IsNullOrEmpty(token) ? 0 : (value.Length - value.Replace(token, string.Empty).Length) / token.Length;
    public static bool startsWithIgnoreCase(this string value, string prefix) => value != null && prefix != null && value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    public static bool endsWithIgnoreCase(this string value, string suffix) => value != null && suffix != null && value.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
    public static string reverse(this string value) => value == null ? null : new string(value.Reverse().ToArray());
    public static string repeat(this string value, int count) => value == null || count <= 0 ? string.Empty : string.Concat(Enumerable.Repeat(value, count));
    public static string uncapitalize(this string value) => string.IsNullOrEmpty(value) ? value : char.ToLowerInvariant(value[0]) + value.Substring(1);
    public static string swapCase(this string value) => value == null ? null : new string(value.Select(ch => char.IsUpper(ch) ? char.ToLowerInvariant(ch) : char.ToUpperInvariant(ch)).ToArray());
    public static bool isAllLowerCase(this string value) => !string.IsNullOrEmpty(value) && value.All(ch => !char.IsLetter(ch) || char.IsLower(ch));
    public static bool isAllUpperCase(this string value) => !string.IsNullOrEmpty(value) && value.All(ch => !char.IsLetter(ch) || char.IsUpper(ch));
    public static string stripHtmlTags(this string value) => value == null ? null : global::System.Text.RegularExpressions.Regex.Replace(value, "<[^>]*>", string.Empty);
    public static string substringBetween(this string value, string open, string close)
    {
        if (value == null || open == null || close == null) return null;
        var start = value.IndexOf(open, StringComparison.Ordinal);
        if (start < 0) return null;
        start += open.Length;
        var end = value.IndexOf(close, start, StringComparison.Ordinal);
        return end < 0 ? null : value.Substring(start, end - start);
    }
    public static string substringBetween(this string value, string token) => substringBetween(value, token, token);
    public static string difference(this string value, string other)
    {
        if (value == null) return other;
        if (other == null) return value;
        var index = 0;
        while (index < value.Length && index < other.Length && value[index] == other[index]) index++;
        return other.Substring(index);
    }
    public static int charAt(this string value, int index)
    {
        if (value == null) throw new NullPointerException();
        if (index < 0 || index >= value.Length) throw new StringException("Starting index out of bounds: " + index);
        return value[index];
    }
    public static string center(this string value, int size) => center(value, size, " ");
    public static string center(this string value, int size, string pad)
    {
        if (value == null || size <= value.Length) return value;
        pad = string.IsNullOrEmpty(pad) ? " " : pad;
        var total = size - value.Length;
        var left = total / 2;
        var right = total - left;
        return RepeatPad(pad, left) + value + RepeatPad(pad, right);
    }
    public static string mid(this string value, int start, int length)
    {
        if (value == null) return null;
        if (length < 0 || start >= value.Length) return string.Empty;
        if (start < 0) start = 0;
        if (start + length > value.Length) length = value.Length - start;
        return value.Substring(start, length);
    }
    public static bool containsAny(this string value, string chars)
    {
        if (string.IsNullOrEmpty(value) || string.IsNullOrEmpty(chars)) return false;
        return value.IndexOfAny(chars.ToCharArray()) >= 0;
    }
    public static bool containsNone(this string value, string chars)
    {
        if (value == null || chars == null) return true;
        return !containsAny(value, chars);
    }
    public static bool containsOnly(this string value, string chars)
    {
        if (value == null || chars == null) return false;
        if (value.Length == 0) return true;
        if (chars.Length == 0) return false;
        foreach (var ch in value)
        {
            if (chars.IndexOf(ch) < 0) return false;
        }

        return true;
    }
    public static bool containsWhitespace(this string value) => !string.IsNullOrEmpty(value) && value.Any(char.IsWhiteSpace);
    public static int hashCode(this string value)
    {
        if (value == null) throw new NullPointerException();
        var hash = 0;
        foreach (var ch in value)
        {
            hash = unchecked((31 * hash) + ch);
        }

        return hash;
    }
    public static Apex.System.List<int> getChars(this string value)
    {
        if (value == null) throw new NullPointerException();
        var chars = new Apex.System.List<int>();
        foreach (var ch in value) chars.add(ch);
        return chars;
    }
    public static int codePointAt(this string value, int index)
    {
        if (value == null) throw new NullPointerException();
        if (index < 0 || index >= value.Length) throw new StringException("Index out of bounds: " + index);
        return char.ConvertToUtf32(value, index);
    }
    public static int codePointBefore(this string value, int index)
    {
        if (value == null) throw new NullPointerException();
        if (index <= 0 || index > value.Length) throw new StringException("Index out of bounds: " + index);
        var prior = index - 1;
        if (prior > 0 && char.IsLowSurrogate(value[prior]) && char.IsHighSurrogate(value[prior - 1])) prior--;
        return char.ConvertToUtf32(value, prior);
    }
    public static int codePointCount(this string value, int start, int end)
    {
        if (value == null) throw new NullPointerException();
        if (start < 0 || end < start || end > value.Length) throw new StringException("Index out of bounds");
        var count = 0;
        for (var i = start; i < end; i++)
        {
            count++;
            if (char.IsHighSurrogate(value[i]) && i + 1 < end && char.IsLowSurrogate(value[i + 1])) i++;
        }

        return count;
    }
    public static int getLevenshteinDistance(this string value, string other)
    {
        if (value == null || other == null) throw new NullPointerException();
        var n = value.Length;
        var m = other.Length;
        var prev = new int[m + 1];
        var curr = new int[m + 1];
        for (var j = 0; j <= m; j++) prev[j] = j;
        for (var i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (var j = 1; j <= m; j++)
            {
                var cost = value[i - 1] == other[j - 1] ? 0 : 1;
                curr[j] = global::System.Math.Min(global::System.Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }

            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }
    public static string escapeJava(this string value)
    {
        if (value == null) return null;
        var builder = new global::System.Text.StringBuilder();
        foreach (var ch in value)
        {
            builder.Append(ch switch
            {
                '\\' => "\\\\",
                '"' => "\\\"",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                '\b' => "\\b",
                '\f' => "\\f",
                _ => ch < 32 || ch > 126 ? "\\u" + ((int)ch).ToString("X4") : ch.ToString()
            });
        }

        return builder.ToString();
    }
    public static string unescapeJava(this string value)
    {
        if (value == null) return null;
        return global::System.Text.RegularExpressions.Regex.Replace(value, @"\\u([0-9a-fA-F]{4})|\\(.)", match =>
        {
            if (match.Groups[1].Success)
            {
                return ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString();
            }

            return match.Groups[2].Value switch
            {
                "n" => "\n",
                "r" => "\r",
                "t" => "\t",
                "b" => "\b",
                "f" => "\f",
                var other => other
            };
        });
    }
    public static string escapeUnicode(this string value)
    {
        if (value == null) return null;
        var builder = new global::System.Text.StringBuilder();
        foreach (var ch in value)
        {
            builder.Append(ch > 127 ? "\\u" + ((int)ch).ToString("x4") : ch.ToString());
        }

        return builder.ToString();
    }
    public static string unescapeUnicode(this string value) => unescapeJava(value);

    private static string RepeatPad(string pad, int length)
    {
        if (length <= 0) return string.Empty;
        var builder = new global::System.Text.StringBuilder(length);
        while (builder.Length < length) builder.Append(pad);
        return builder.ToString().Substring(0, length);
    }

    private static string EscapeHtml(string value) => (value ?? string.Empty).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");
    private static string UnescapeHtml(string value) => (value ?? string.Empty).Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&#39;", "'").Replace("&amp;", "&");
}

public static class PrimitiveExtensions
{
    public static decimal setScale(this decimal value, int scale) => setScale(value, scale, RoundingMode.HALF_EVEN);
    public static decimal? setScale(this decimal? value, int scale) => value == null ? null : setScale(value.Value, scale);
    public static decimal setScale(this decimal value, int scale, RoundingMode mode) => DecimalMath.SetScale(value, scale, mode);
    public static decimal? setScale(this decimal? value, int scale, RoundingMode mode) => value == null ? null : setScale(value.Value, scale, mode);
    public static decimal divide(this decimal value, decimal divisor, int scale) => DecimalMath.Divide(value, divisor, scale, RoundingMode.HALF_EVEN);
    public static decimal? divide(this decimal? value, decimal divisor, int scale) => value == null ? null : divide(value.Value, divisor, scale);
    public static decimal round(this decimal value) => decimal.Round(value, 0, MidpointRounding.ToEven);
    public static decimal? round(this decimal? value) => value == null ? null : round(value.Value);
    public static decimal round(this decimal value, RoundingMode mode) => setScale(value, 0, mode);
    // Out-of-range values keep their low 32 bits, as java.math.BigDecimal.intValue does.
    public static int intValue(this decimal value)
    {
        var whole = decimal.Truncate(value);
        if (whole >= int.MinValue && whole <= int.MaxValue) return (int)whole;
        return unchecked((int)(uint)((whole % 4294967296m + 4294967296m) % 4294967296m));
    }
    public static int? intValue(this decimal? value) => value == null ? null : intValue(value.Value);
    public static long longValue(this decimal value) => (long)value;
    public static long? longValue(this decimal? value) => value == null ? null : (long)value.Value;
    public static double doubleValue(this decimal value) => (double)value;
    public static string toPlainString(this decimal value) => value.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
    public static string format(this decimal value) => global::Apex.System.NumberFormat.Format(value);
    public static string format(this int value) => global::Apex.System.NumberFormat.Format(value);
    public static string format(this long value) => global::Apex.System.NumberFormat.Format(value);
    public static string format(this double value) => global::Apex.System.NumberFormat.Format(value);
    public static int intValue(this double value) => (int)value;
    public static long longValue(this double value) => (long)value;
    public static long round(this double value) => (long)global::System.Math.Round(value, MidpointRounding.AwayFromZero);
    public static int intValue(this long value) => (int)value;
    public static int intValue(this int value) => value;
    public static long longValue(this int value) => value;
    public static double doubleValue(this int value) => value;
    public static double doubleValue(this long value) => value;
    public static decimal abs(this decimal value) => global::System.Math.Abs(value);
    public static decimal? abs(this decimal? value) => value == null ? null : abs(value.Value);
    public static decimal pow(this decimal value, int exponent)
    {
        if (exponent < 0 || exponent > 999999999) throw new MathException("Exponent is out of range");
        if (exponent == 0) return 1m;
        var exp = exponent;
        var result = 1m;
        var factor = value;
        while (exp > 0)
        {
            if ((exp & 1) == 1) result *= factor;
            factor *= factor;
            exp >>= 1;
        }

        return result;
    }
    public static int scale(this decimal value) => (decimal.GetBits(value)[3] >> 16) & 0x7F;
    public static int? scale(this decimal? value) => value == null ? null : scale(value.Value);
    public static int precision(this decimal value) => global::Apex.System.OrgCCompat.Precision(value);
    public static decimal stripTrailingZeros(this decimal value)
    {
        var text = value.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
        if (text.IndexOf('.') < 0) return value;
        text = text.TrimEnd('0').TrimEnd('.');
        return decimal.Parse(text, global::System.Globalization.CultureInfo.InvariantCulture);
    }
    public static decimal? stripTrailingZeros(this decimal? value) => value == null ? null : stripTrailingZeros(value.Value);
}

public static class ObjectExtensions
{
    public static string toString(this object value) => value == null ? null : value is Apex.System.System.AccessLevel ? Apex.System.ApexText.Format(value) : value.ToString();
    public static string toString(this int value) => value.ToString();
    public static string toString(this long value) => value.ToString();
    public static string toString(this decimal value) => value.ToString();
    public static string toString(this bool value) => value.ToString();
}

public static class CloneExtensions
{
    public static T clone<T>(this T source) where T : class
    {
        if (source == null)
        {
            return null;
        }

        var cloneMethod = typeof(object).GetMethod("MemberwiseClone", global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.NonPublic);
        return (T)cloneMethod.Invoke(source, null);
    }
}

public static class ApexLists
{
    public static bool IsList(object value) => value is global::System.Collections.IEnumerable && value is not string;

    public static Apex.System.List<object> AsObjectList(object value)
    {
        if (value == null)
        {
            return null;
        }

        if (value is Apex.System.List<object> objects)
        {
            return objects;
        }

        if (value is global::System.Collections.IEnumerable enumerable && value is not string)
        {
            var list = new Apex.System.List<object>();
            foreach (var item in enumerable)
            {
                list.add(ApexBoxing.Unbox(item));
            }

            return list;
        }

        throw new global::System.InvalidCastException("Unable to cast object of type '" + value.GetType() + "' to type 'Apex.System.List`1[System.Object]'.");
    }
}

public static class ApexCast
{
    // An Id held in an Object can be cast to String.
    public static string ToString(object value) => value is ID id ? id.ToString() : (string)Apex.System.Wide10ACompat.Original(value);

    public static T To<T>(object value)
    {
        value = ApexBoxing.Unbox(value);
        if (value == null)
        {
            return default;
        }
        if (value is not T) value = Apex.System.Wide8BCompat.RecordView<T>(Apex.System.IterableOrigin.Of(value));

        if (ApexBoxing.Underlying(typeof(T)) is { } raw && raw.IsInstanceOfType(value)) return (T)ApexBoxing.Wrap(value, typeof(T));
        if (value is T typed)
        {
            return typed;
        }

        if (typeof(T) == typeof(Apex.System.Datetime) && value is Apex.System.Date date) return (T)(object)date.toDatetime();
        if (typeof(T) == typeof(string) && value is ID id) return (T)(object)id.ToString();
        if (typeof(T) == typeof(ID) && value is string idText) return (T)(object)ID.valueOf(idText);

        throw new Apex.System.TypeException("Invalid conversion from runtime type " + CastSource(Apex.System.Wide10ACompat.Original(value)) + " to " + ApexTypeName(typeof(T)));
    }

    public static string RuntimeTypeName(object value)
    {
        if (value == null)
        {
            return "null";
        }

        value = ApexBoxing.Unbox(value);
        if (value is string) return "String";
        if (value is int) return "Integer";
        if (value is long) return "Long";
        if (value is decimal) return "Decimal";
        if (value is double) return "Double";
        if (value is bool) return "Boolean";
        if (value is Apex.System.Date) return "Date";
        if (value is Apex.System.Datetime) return "Datetime";
        if (value is Apex.System.Time) return "Time";
        if (value is Apex.System.ID) return "Id";
        if (value is Apex.System.SObject sobj) return sobj.ApiName;
        return value.GetType().Name;
    }

    private static string CollectionName(global::System.Type type)
    {
        if (type.IsGenericType && type.Name.Contains('`')) return type.Name[..type.Name.IndexOf('`')] + "<" + string.Join(",", type.GetGenericArguments().Select(CollectionName)) + ">";
        var name = Apex.System.ApexCovariance.Name(type);
        return type.Assembly == typeof(Apex.System.ID).Assembly && Apex.System.ApexReflection.IsSchemaType(name) ? "Schema." + name : name;
    }

    private static string CastSource(object value) => value is Apex.System.IApexCollection && value.GetType().IsGenericType ? CollectionName(value.GetType()) : value is Apex.System.SObject ? RuntimeTypeName(value) : value.GetType().IsNested ? UserName(value.GetType()) : RuntimeTypeName(value);

    private static string UserName(global::System.Type type) =>
        type.IsNested && type.Assembly != typeof(Apex.System.ID).Assembly ? Apex.System.ApexExceptions.QualifiedName(type) : type.Name;

    private static string ApexTypeName(global::System.Type type) => ApexBoxing.Underlying(type) != null ? type.Name.Substring(4) : UserName(type);
}

public static class ApexUnbox
{
    public static int? ToInt(object value) => value == null ? null : global::System.Convert.ToInt32(ApexBoxing.Unbox(value));
    public static long? ToLong(object value) => value == null ? null : global::System.Convert.ToInt64(ApexBoxing.Unbox(value));
    public static decimal? ToDecimal(object value)
    {
        if (value == null) return null;
        try { return global::System.Convert.ToDecimal(ApexBoxing.Unbox(value)); }
        catch (global::System.Exception e) when (e is FormatException or InvalidCastException)
        {
            throw new TypeException("Invalid conversion from runtime type " + ApexCast.RuntimeTypeName(ApexBoxing.Unbox(value)) + " to Decimal");
        }
    }
    public static double? ToDouble(object value) => value == null ? null : global::System.Convert.ToDouble(ApexBoxing.Unbox(value));
    public static bool? ToBool(object value) => value == null ? null : global::System.Convert.ToBoolean(ApexBoxing.Unbox(value));
    public static string ToApexString(object value) => value == null ? null : value as string ?? value.ToString();
}

public static class ApexEquals
{
    public static bool Eq(object left, object right)
    {
        left = ApexBoxing.Unbox(left);
        right = ApexBoxing.Unbox(right);
        if (left is string leftText && right is string rightText)
        {
            return string.Equals(leftText, rightText, StringComparison.OrdinalIgnoreCase);
        }

        // Equals(string, ID) is asymmetric; compare through the Id either way.
        if ((left is string && right is ID) || (left is ID && right is string))
        {
            var (id, text) = left is ID l ? (l, (string)right) : ((ID)right, (string)left);
            return text.Trim().Length is 15 or 18 && id.Equals(text);
        }

        if (IsNumber(left) && IsNumber(right))
        {
            if ((left is double || right is double) && global::System.Math.Max(global::System.Math.Abs(global::System.Convert.ToDouble(left)), global::System.Math.Abs(global::System.Convert.ToDouble(right))) > 7.9e28)
                return global::System.Convert.ToDouble(left) == global::System.Convert.ToDouble(right);
            if (left is double l && right is decimal r) return Same(l, r);
            if (left is decimal l2 && right is double r2) return Same(r2, l2);
            return global::System.Convert.ToDecimal(left) == global::System.Convert.ToDecimal(right);
        }

        if (Wide4ECompat.SameInstant(left, right, out var instant)) return instant;
        if (left is SObject record && right is SObject other) return record.SameRecord(other);
        if (left is string idText && right is ID rightId) return idText.Trim().Length is 15 or 18 && rightId.Equals(idText);

        return Equals(left, right);
    }

    // Casting a double to decimal keeps 15 digits, so compare at full double precision.
    public static bool Same(double value, decimal other) => value == double.Parse(other.ToString(global::System.Globalization.CultureInfo.InvariantCulture), global::System.Globalization.CultureInfo.InvariantCulture) || (decimal)value == other;

    public static bool Neq(object left, object right) => !Eq(left, right);

    private static bool IsNumber(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;
}

public static class CollectionExtensions
{
    public static bool IsEmpty<T>(this Apex.System.List<T> list) => list == null || list.isEmpty();
    public static bool isEmpty<T>(this Apex.System.List<T> list) => list == null || list.size() == 0;
}
