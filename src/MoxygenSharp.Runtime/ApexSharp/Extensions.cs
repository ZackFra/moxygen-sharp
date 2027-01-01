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
    public static string substring(this string value, int start)
    {
        if (value == null) throw new NullPointerException();
        if (start < 0 || start > value.Length) throw new StringException("Starting index out of bounds: " + start);
        return value.Substring(start);
    }

    public static string substring(this string value, int start, int end)
    {
        if (value == null) throw new NullPointerException();
        if (start < 0 || end < start || end > value.Length) throw new StringException("Substring indexes out of bounds");
        return value.Substring(start, end - start);
    }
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
                list.add(item);
            }

            return list;
        }

        throw new global::System.InvalidCastException("Unable to cast object of type '" + value.GetType() + "' to type 'Apex.System.List`1[System.Object]'.");
    }
}

public static class ApexCast
{
    public static T To<T>(object value)
    {
        if (value == null)
        {
            return default;
        }

        if (value is T typed)
        {
            return typed;
        }

        throw new Apex.System.TypeException("Invalid conversion from runtime type " + RuntimeTypeName(value) + " to " + ApexTypeName(typeof(T)));
    }

    public static string RuntimeTypeName(object value)
    {
        if (value == null)
        {
            return "null";
        }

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

    private static string ApexTypeName(global::System.Type type) => type.Name;
}

public static class ApexUnbox
{
    public static int? ToInt(object value) => value == null ? null : global::System.Convert.ToInt32(value);
    public static long? ToLong(object value) => value == null ? null : global::System.Convert.ToInt64(value);
    public static decimal? ToDecimal(object value) => value == null ? null : global::System.Convert.ToDecimal(value);
    public static double? ToDouble(object value) => value == null ? null : global::System.Convert.ToDouble(value);
    public static bool? ToBool(object value) => value == null ? null : global::System.Convert.ToBoolean(value);
    public static string ToApexString(object value) => value == null ? null : value as string ?? value.ToString();
}

public static class ApexEquals
{
    public static bool Eq(object left, object right)
    {
        if (left is string leftText && right is string rightText)
        {
            return string.Equals(leftText, rightText, StringComparison.OrdinalIgnoreCase);
        }

        if (IsNumber(left) && IsNumber(right))
        {
            return global::System.Convert.ToDecimal(left) == global::System.Convert.ToDecimal(right);
        }

        return Equals(left, right);
    }

    public static bool Neq(object left, object right) => !Eq(left, right);

    private static bool IsNumber(object value) =>
        value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal;
}

public static class CollectionExtensions
{
    public static bool IsEmpty<T>(this Apex.System.List<T> list) => list == null || list.isEmpty();
    public static bool isEmpty<T>(this Apex.System.List<T> list) => list == null || list.size() == 0;
}
