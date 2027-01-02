using global::System.Globalization;
using global::System.Text.RegularExpressions;

namespace Apex.System;

public static partial class String
{
    public static string fromCharArray(IEnumerable<ApexInteger> charArray) => fromCharArray(charArray?.Select(ApexInteger.V));

    public static string fromCharArray(IEnumerable<int> charArray)
    {
        if (charArray == null) throw new NullPointerException("Argument cannot be null.");
        var sb = new StringBuilder();
        foreach (var c in charArray)
        {
            sb.Append((char)c);
        }

        return sb.ToString();
    }

    public static string getCommonPrefix(IEnumerable<string> strings)
    {
        var items = strings?.ToList();
        if (items == null || items.Count == 0) return "";
        var prefix = items[0];
        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item)) return "";
            var i = 0;
            while (i < prefix.Length && i < item.Length && prefix[i] == item[i]) i++;
            prefix = prefix.Substring(0, i);
        }

        return prefix;
    }

    public static bool isNotEmpty(string value) => !string.IsNullOrEmpty(value);
    public static string join(List<ApexInteger> values, string separator) => join<ApexInteger>(values, separator);
    public static string join(Set<ApexInteger> values, string separator) => join<ApexInteger>(values, separator);
    public static string format(string pattern, List<ApexInteger> args) => format<ApexInteger>(pattern, args);
    public static string join(List<ApexLong> values, string separator) => join<ApexLong>(values, separator);
    public static string join(Set<ApexLong> values, string separator) => join<ApexLong>(values, separator);
    public static string format(string pattern, List<ApexLong> args) => format<ApexLong>(pattern, args);
    public static string join(List<ApexDecimal> values, string separator) => join<ApexDecimal>(values, separator);
    public static string join(Set<ApexDecimal> values, string separator) => join<ApexDecimal>(values, separator);
    public static string format(string pattern, List<ApexDecimal> args) => format<ApexDecimal>(pattern, args);
    public static string join(List<ApexDouble> values, string separator) => join<ApexDouble>(values, separator);
    public static string join(Set<ApexDouble> values, string separator) => join<ApexDouble>(values, separator);
    public static string format(string pattern, List<ApexDouble> args) => format<ApexDouble>(pattern, args);
    public static string join(List<ApexBoolean> values, string separator) => join<ApexBoolean>(values, separator);
    public static string join(Set<ApexBoolean> values, string separator) => join<ApexBoolean>(values, separator);
    public static string format(string pattern, List<ApexBoolean> args) => format<ApexBoolean>(pattern, args);
    public static string join<T>(IEnumerable<T> values, string separator) =>
        string.Join(Wide13AText.Arg(separator), (values ?? Enumerable.Empty<T>()).Select(v => JoinText(v)));
    private static string JoinText(object v) => v is Date day ? day.JavaText() : v is Blob blob ? blob.JavaText : ApexBoxing.Unbox(v) switch
    {
        null => "",
        bool b => b ? "true" : "false",
        double d => DoubleFormat.Text(d),
        decimal m => Wide15ADecimal.TextOf(v) ?? DoubleDecimal.Text(m),
        var o => Convert.ToString(o, CultureInfo.InvariantCulture)
    };
    public static string valueOfGmt(object value) => value is Datetime dt ? dt.GmtText() : value == null ? null : Convert.ToString(ApexBoxing.Unbox(value), CultureInfo.InvariantCulture);
    public static string format<T>(string pattern, List<T> args) => format(pattern, args == null ? null : new List<object>(args.Cast<object>().Select(ApexBoxing.Unbox)));
}

public static class StdlibStringExtensions
{
    private static string Req(string v) => v ?? throw new NullPointerException("Attempt to de-reference a null object");

    public static string abbreviate(this string v, int maxWidth, int offset) => Abbreviate(v, maxWidth, offset);

    internal static string Abbreviate(string v, int max, int offset)
    {
        Req(v);
        if (max < 4) throw new StringException("Minimum abbreviation width is 4");
        if (v.Length <= max) return v;
        if (offset > v.Length) offset = v.Length;
        if (v.Length - offset < max - 3) offset = v.Length - (max - 3);
        if (offset <= 4) return v.Substring(0, max - 3) + "...";
        if (max < 7) throw new StringException("Minimum abbreviation width with offset is 7");
        if (offset + max - 3 < v.Length) return "..." + Abbreviate(v.Substring(offset), max - 3, 0);
        return "..." + v.Substring(v.Length - (max - 3));
    }

    public static int indexOfAny(this string v, string chars) => string.IsNullOrEmpty(Req(v)) | string.IsNullOrEmpty(Wide13AText.Arg(chars)) ? -1 : v.IndexOfAny(chars.ToCharArray());
    public static int indexOfAnyBut(this string v, string chars)
    {
        if (string.IsNullOrEmpty(Req(v)) | string.IsNullOrEmpty(Wide13AText.Arg(chars))) return -1;
        for (var i = 0; i < v.Length; i++) if (chars.IndexOf(v[i]) < 0) return i;
        return -1;
    }

    public static int indexOfChar(this string v, int ch) => indexOfChar(v, ch, 0);
    public static int indexOfChar(this string v, int ch, int start)
    {
        Req(v);
        if (start < 0) start = 0;
        if (start >= v.Length) return -1;
        return ch <= 0xFFFF ? v.IndexOf((char)ch, start) : v.IndexOf(char.ConvertFromUtf32(ch), start, StringComparison.Ordinal);
    }

    public static int indexOfDifference(this string v, string other)
    {
        Req(v);
        Wide13AText.Arg(other);
        if (v == other) return -1;
        var i = 0;
        while (i < v.Length && i < other.Length && v[i] == other[i]) i++;
        return i;
    }

    public static int lastIndexOfChar(this string v, int ch) => lastIndexOfChar(v, ch, Req(v).Length - 1);
    public static int lastIndexOfChar(this string v, int ch, int end)
    {
        Req(v);
        if (end < 0 || v.Length == 0) return -1;
        end = global::System.Math.Min(end, v.Length - 1);
        return ch <= 0xFFFF ? v.LastIndexOf((char)ch, end) : v.Substring(0, global::System.Math.Min(v.Length, end + 2)).LastIndexOf(char.ConvertFromUtf32(ch), StringComparison.Ordinal);
    }

    public static bool isAlphaSpace(this string v) => Req(v).All(c => char.IsLetter(c) || c == ' ');
    public static bool isAlphanumericSpace(this string v) => Req(v).All(c => char.IsLetterOrDigit(c) || c == ' ');
    public static bool isNumericSpace(this string v) => Req(v).All(c => char.IsDigit(c) || c == ' ');
    public static bool isAsciiPrintable(this string v) => Req(v).All(c => c >= 32 && c < 127);

    public static int offsetByCodePoints(this string v, int index, int offset)
    {
        Req(v);
        if (index < 0 || index > v.Length) throw new StringException("Starting position out of bounds: " + index);
        var asked = offset;
        for (; offset > 0; offset--)
        {
            if (index >= v.Length) throw new StringException("Code point offset out of bounds: " + asked);
            index += char.IsHighSurrogate(v[index]) && index + 1 < v.Length && char.IsLowSurrogate(v[index + 1]) ? 2 : 1;
        }

        for (; offset < 0; offset++)
        {
            if (index <= 0) throw new StringException("Code point offset out of bounds: " + asked);
            index--;
            if (char.IsLowSurrogate(v[index]) && index > 0 && char.IsHighSurrogate(v[index - 1])) index--;
        }

        return index;
    }

    public static string overlay(this string v, string overlay, int start, int end)
    {
        Req(v);
        Wide13AText.Arg(overlay);
        start = global::System.Math.Clamp(start, 0, v.Length);
        end = global::System.Math.Clamp(end, 0, v.Length);
        if (start > end) (start, end) = (end, start);
        return v.Substring(0, start) + overlay + v.Substring(end);
    }

    public static string removeStartIgnoreCase(this string v, string remove) =>
        !string.IsNullOrEmpty(Wide13AText.Arg(remove)) && Req(v).StartsWith(remove, StringComparison.OrdinalIgnoreCase) ? v.Substring(remove.Length) : Req(v);
    public static string removeEndIgnoreCase(this string v, string remove) =>
        !string.IsNullOrEmpty(Wide13AText.Arg(remove)) && Req(v).EndsWith(remove, StringComparison.OrdinalIgnoreCase) ? v.Substring(0, v.Length - remove.Length) : Req(v);
    public static string repeat(this string v, string separator, int count) => count <= 0 ? "" : string.Join(Wide13AText.Arg(separator), Enumerable.Repeat(Req(v), count));
    public static string replaceOnce(this string v, string target, string replacement)
    {
        if (string.IsNullOrEmpty(Req(v)) || string.IsNullOrEmpty(target) || replacement == null) return v;
        var i = v.IndexOf(target, StringComparison.Ordinal);
        return i < 0 ? v : v.Substring(0, i) + replacement + v.Substring(i + target.Length);
    }

    public static List<string> splitByCharacterType(this string v) => SplitByType(Req(v), false);
    public static List<string> splitByCharacterTypeCamelCase(this string v) => SplitByType(Req(v), true);

    private static List<string> SplitByType(string v, bool camel)
    {
        var parts = new List<string>();
        if (v.Length == 0) return parts;
        var start = 0;
        var current = char.GetUnicodeCategory(v[0]);
        for (var i = 1; i < v.Length; i++)
        {
            var type = char.GetUnicodeCategory(v[i]);
            if (type == current) continue;
            if (camel && type == UnicodeCategory.LowercaseLetter && current == UnicodeCategory.UppercaseLetter)
            {
                if (i - 1 != start) { parts.add(v.Substring(start, i - 1 - start)); start = i - 1; }
            }
            else
            {
                parts.add(v.Substring(start, i - start));
                start = i;
            }

            current = type;
        }

        parts.add(v.Substring(start));
        return parts;
    }

    public static string toLowerCase(this string v, string locale) => Req(v).ToLower(Culture(locale));
    public static string toUpperCase(this string v, string locale) => Req(v).ToUpper(Culture(locale));
    private static CultureInfo Culture(string locale)
    {
        try { return string.IsNullOrEmpty(locale) ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(locale.Replace('_', '-')); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
    }

    public static string unescapeEcmaScript(this string v) => Apex.ApexSharp.Extensions.StringExtensions.unescapeJava(Req(v));

    public static int getLevenshteinDistance(this string v, string other, int threshold)
    {
        if (threshold < 0) throw new StringException("Threshold must not be negative");
        var d = Apex.ApexSharp.Extensions.StringExtensions.getLevenshteinDistance(v, Wide13AText.Arg(other));
        return d <= threshold ? d : -1;
    }

    public static string template(this string v, Map<string, object> args) => template<object>(v, args);
    public static string template<T>(this string v, Map<string, T> args)
    {
        Req(v);
        if (args == null) throw new NullPointerException("Argument cannot be null.");
        return Regex.Replace(v, @"\$\{([^}]*)\}", m =>
        {
            var key = m.Groups[1].Value;
            if (!args.containsKey(key)) throw new StringException("No value found for key " + key);
            return Convert.ToString(ApexBoxing.Unbox(args.get(key)), CultureInfo.InvariantCulture);
        });
    }
}

public static class StdlibEnumExtensions
{
    public static int compareTo<T>(this T value, T other) where T : struct, Enum => ApexEnumMethods.ordinal(value) - ApexEnumMethods.ordinal(other);
    public static bool equals<T>(this T value, object other) where T : struct, Enum => value.Equals(other);
    public static int hashCode<T>(this T value) where T : struct, Enum => value.GetHashCode();
    public static int hashCode(this object value) => value is SObject record ? record.ContentHash() : value is IApexCollection collection ? collection.hashCode() : Wide19CCompat.Hash(value ?? throw new NullPointerException());
    public static bool equals(this object value, object other) => Wide19CCompat.Same(value ?? throw new NullPointerException(), other);
}

public static partial class ApexEnums
{
    public static T ValueOf<T>(string name) where T : struct, Enum
    {
        if (name == null) throw new NoSuchElementException("No enum value found called null");
        foreach (var value in Enum.GetValues<T>())
        {
            if (string.Equals(value.ToString(), name, StringComparison.OrdinalIgnoreCase)) return value;
        }

        throw new NoSuchElementException("No enum value found called " + name.TrimStart());
    }
}

// Entry points the transpiler emits for user Apex only, so Moxygen keeps its legacy behavior.
public static class ApexStdlib
{
    public static bool Eq(object left, object right)
    {
        left = ApexBoxing.Unbox(left);
        right = ApexBoxing.Unbox(right);
        if (left is ID || right is ID) ID.CheckCompared(left, right);
        if (left is not IApexCollection) left = IterableOrigin.Of(left);
        if (right is not IApexCollection) right = IterableOrigin.Of(right);
        if (left != null && right != null && !ReferenceEquals(left, right) && left is not string && !left.GetType().IsValueType &&
            (left is IApexCollection || left.GetType().Assembly != typeof(ApexStdlib).Assembly))
        {
            return ApexValues.Same(left, right);
        }

        if ((left is double || right is double) && Wide21CCompat.Same(left, right) is { } same) return same;
        return Apex.ApexSharp.Extensions.ApexEquals.Eq(left, right);
    }

    public static bool Neq(object left, object right) => !Eq(left, right);

    public static bool BooleanValueOf(object value) => (value = ApexBoxing.Unbox(value)) is bool b ? b : value != null && string.Equals(Convert.ToString(value, CultureInfo.InvariantCulture), "true", StringComparison.OrdinalIgnoreCase);

    public static List<string> apexSplit(this string value, string pattern) => apexSplit(value, pattern, 0);
    public static List<string> apexSplit(this string value, string pattern, int limit)
    {
        if (value == null || pattern == null) throw new NullPointerException("Argument cannot be null.");
        return Pattern.compile(pattern).split(value, limit);
    }

    public static List<string> apexSplit(this Pattern value, string input) => value.split(input);
    public static List<string> apexSplit(this Pattern value, string input, int limit) => value.split(input, limit);
    public static dynamic apexSplit(this object value, params object[] args) => Fallback(value, "split", args);

    public static void apexSort<T>(this List<T> list)
    {
        if (list != null && list.SortOrigins()) return;
        if (list != null) ApexCovariance.CheckSortable(list);
        if (Wide11ACompat.Sort(list)) return;
        if (typeof(T) == typeof(string) || typeof(T) == typeof(object) || ApexBoxing.Underlying(typeof(T)) != null) list.StableSort((a, b) => ApexValues.Compare(a, b));
        else list.sort();
    }

    public static void apexSort<T>(this List<T> list, Comparator<T> comparator)
    {
        if (comparator == null) throw new NullPointerException("Argument cannot be null");
        list.StableSort(comparator.compare);
    }

    public static void apexSort(this object value, params object[] args) => Fallback(value, "sort", args);

    public static string apexFormat(this Datetime value, string pattern) => (value ?? throw new NullPointerException()).format(pattern, UserClock.Zone?.getID() ?? "GMT");
    public static string apexFormat(this Datetime value, string pattern, string zone) => (value ?? throw new NullPointerException()).format(pattern, Wide13AText.Arg(zone));
    public static string apexFormatGmt(this Datetime value, string pattern) => (value ?? throw new NullPointerException()).format(pattern, "GMT");
    public static string apexFormat(this Date value, string pattern) => SimpleDateFormat.Format(value.toDateTime(), pattern, TimeZone.getTimeZone("GMT"));
    public static dynamic apexFormat(this object value, params object[] args) => Fallback(value, "format", args);

    private static object Fallback(object target, string name, object[] args)
    {
        if (target == null) throw new NullPointerException("Attempt to de-reference a null object");
        var flags = global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.NonPublic | global::System.Reflection.BindingFlags.InvokeMethod | global::System.Reflection.BindingFlags.OptionalParamBinding;
        try
        {
            if (target is ApexValue) target = ApexBoxing.Unbox(target);
            if (args != null && args.Any(a => a is ApexValue))
            {
                var method = target.GetType().GetMethods(flags).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length);
                if (method != null)
                {
                    var parameters = method.GetParameters();
                    args = args.Select((a, i) => ApexBoxing.Coerce(a, parameters[i].ParameterType)).ToArray();
                }
            }

            return target.GetType().InvokeMember(name, flags, null, target, args);
        }
        catch (global::System.Reflection.TargetInvocationException ex) when (ex.InnerException != null)
        {
            global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}

public static partial class ApexAssert
{
    public static void areEqual(object expected, object actual) => Wide9MCompat.Equal(expected, actual, null);
    public static void areEqual(object expected, object actual, string message) => Wide9MCompat.Equal(expected, actual, Wide9MCompat.Arg(message, 3));
    public static void areNotEqual(object expected, object actual) => Wide9MCompat.NotEqual(expected, actual, null);
    public static void areNotEqual(object expected, object actual, string message) => Wide9MCompat.NotEqual(expected, actual, Wide9MCompat.Arg(message, 3));

}
