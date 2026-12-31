using Apex.System;

namespace Apex.ApexSharp.Extensions;

public static class StringExtensions
{
    public static string trim(this string value) => value?.Trim();
    public static string toLowerCase(this string value) => value?.ToLowerInvariant();
    public static string toUpperCase(this string value) => value?.ToUpperInvariant();
    public static bool contains(this string value, string other) => value != null && other != null && value.Contains(other);
    public static bool containsIgnoreCase(this string value, string other) => value != null && other != null && value.IndexOf(other, StringComparison.OrdinalIgnoreCase) >= 0;
    public static bool startsWith(this string value, string other) => value != null && other != null && value.StartsWith(other);
    public static bool endsWith(this string value, string other) => value != null && other != null && value.EndsWith(other);
    public static bool equals(this string value, string other) => string.Equals(value, other);
    public static bool equalsIgnoreCase(this string value, string other) => string.Equals(value, other, StringComparison.OrdinalIgnoreCase);
    public static int length(this string value) => value?.Length ?? 0;
    public static string substring(this string value, int start) => value.Substring(start);
    public static string substring(this string value, int start, int end) => value.Substring(start, end - start);
    public static string subString(this string value, int start) => substring(value, start);
    public static string subString(this string value, int start, int end) => substring(value, start, end);
    public static bool isAlpha(this string value) => !string.IsNullOrEmpty(value) && value.All(char.IsLetter);
    public static bool isAlphanumeric(this string value) => !string.IsNullOrEmpty(value) && value.All(char.IsLetterOrDigit);
    public static bool isNumeric(this string value) => double.TryParse(value, out _);
    public static bool isWhitespace(this string value) => string.IsNullOrWhiteSpace(value);
    public static string valueOf(this string value) => value;

    public static int indexOf(this string value, string other) => value.IndexOf(other);
    public static string replace(this string value, string oldValue, string newValue) => value.Replace(oldValue, newValue);
    public static string replaceAll(this string value, string pattern, string replacement) => global::System.Text.RegularExpressions.Regex.Replace(value, pattern, replacement);
    public static Apex.System.List<string> split(this string value, string pattern) => new(global::System.Text.RegularExpressions.Regex.Split(value, pattern));
    public static string left(this string value, int length) => value == null ? null : value.Substring(0, global::System.Math.Min(length, value.Length));
    public static string right(this string value, int length) => value == null ? null : value.Substring(global::System.Math.Max(0, value.Length - length));
    public static string substringAfter(this string value, string token)
    {
        var idx = value.IndexOf(token);
        return idx < 0 ? string.Empty : value.Substring(idx + token.Length);
    }
    public static string substringBefore(this string value, string token)
    {
        var idx = value.IndexOf(token);
        return idx < 0 ? value : value.Substring(0, idx);
    }
    public static string substringAfterLast(this string value, string token)
    {
        var idx = value.LastIndexOf(token);
        return idx < 0 ? string.Empty : value.Substring(idx + token.Length);
    }
    public static string substringBeforeLast(this string value, string token)
    {
        var idx = value.LastIndexOf(token);
        return idx < 0 ? value : value.Substring(0, idx);
    }
    public static bool isBlank(this string value) => string.IsNullOrWhiteSpace(value);
    public static string deleteWhitespace(this string value) => string.Concat((value ?? string.Empty).Where(c => !char.IsWhiteSpace(c)));
    public static string normalizeSpace(this string value) => string.Join(" ", (value ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
    public static string capitalize(this string value) => string.IsNullOrEmpty(value) ? value : char.ToUpper(value[0]) + value.Substring(1);
    public static string remove(this string value, string token) => value.Replace(token, string.Empty);
    public static string removeStart(this string value, string token) => value.StartsWith(token) ? value.Substring(token.Length) : value;
    public static string removeEnd(this string value, string token) => value.EndsWith(token) ? value.Substring(0, value.Length - token.Length) : value;
    public static string abbreviate(this string value, int max) => value == null || value.Length <= max ? value : value.Substring(0, max);
    public static int compareTo(this string value, string other) => string.CompareOrdinal(value, other);
}

public static class ObjectExtensions
{
    public static string toString(this object value) => value == null ? null : value.ToString();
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

public static class ApexEquals
{
    public static bool Eq(object left, object right)
    {
        if (left is string leftText && right is string rightText)
        {
            return string.Equals(leftText, rightText, StringComparison.OrdinalIgnoreCase);
        }

        return Equals(left, right);
    }

    public static bool Neq(object left, object right) => !Eq(left, right);
}

public static class CollectionExtensions
{
    public static bool IsEmpty<T>(this Apex.System.List<T> list) => list == null || list.isEmpty();
    public static bool isEmpty<T>(this Apex.System.List<T> list) => list == null || list.size() == 0;
}
