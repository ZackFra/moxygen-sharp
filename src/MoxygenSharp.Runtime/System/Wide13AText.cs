using System.Text;
using System.Text.RegularExpressions;

namespace Apex.System;

internal static class Wide13AText
{
    internal static T Arg<T>(T value) where T : class => value ?? throw new NullPointerException("Argument cannot be null.");
    internal static int Arg(int? value) => value ?? throw new NullPointerException("Argument cannot be null.");

    internal static int IndexOf(string value, string other, int start)
    {
        Arg(other);
        return value.IndexOf(other, global::System.Math.Clamp(start, 0, value.Length), StringComparison.Ordinal);
    }

    internal static string Remove(string value, string token) => Arg(token).Length == 0 ? value : value.Replace(token, "");

    internal static string Reverse(string value)
    {
        var a = value.ToCharArray();
        Array.Reverse(a);
        for (var i = 0; i + 1 < a.Length; i++)
            if (char.IsLowSurrogate(a[i]) && char.IsHighSurrogate(a[i + 1])) { (a[i], a[i + 1]) = (a[i + 1], a[i]); i++; }
        return new string(a);
    }

    internal static string Upper(string value)
    {
        var up = value.ToUpperInvariant();
        if (!up.Any(c => c == 'ß' || c is >= '\ufb00' and <= '\ufb06')) return up;
        var sb = new StringBuilder(up.Length + 2);
        foreach (var c in up)
            sb.Append(c switch
            {
                'ß' => "SS", '\ufb00' => "FF", '\ufb01' => "FI", '\ufb02' => "FL", '\ufb03' => "FFI",
                '\ufb04' => "FFL", '\ufb05' or '\ufb06' => "ST", _ => c.ToString(),
            });
        return sb.ToString();
    }

    // Java's Character.isWhitespace leaves out the non-breaking spaces.
    internal static bool Blank(string value)
    {
        if (value == null) return true;
        foreach (var c in value)
        {
            if (c is >= '\u001c' and <= '\u001f') continue;
            if (!char.IsWhiteSpace(c) || c is '\u00a0' or '\u2007' or '\u202f' or '\u0085') return false;
        }
        return true;
    }

    internal static string Replace(string value, string pattern, string replacement, int count)
    {
        Arg(pattern); Arg(replacement);
        var regex = Pattern.compile(pattern).Regex;
        if (replacement.IndexOfAny(new[] { '\\', '$' }) >= 0 && Problem(regex, replacement) is { } why && regex.IsMatch(value))
            throw new StringException(why.StartsWith("Index out", StringComparison.Ordinal) ? why
                : why + " (Invalid replacement string: '" + replacement + "'. '$' should be escaped if you do not intend to use a backreference. Try using Matcher.quoteReplacement() for your argument)");
        return JavaReplacement.Replace(value, regex, replacement, count, Wide15MRegex.GroupOrder(JavaRegexClasses.CodePoints(pattern)));
    }

    internal static void CheckReplacement(Regex regex, string replacement)
    {
        if (Problem(regex, replacement) is not { } why) return;
        throw new StringException(why.StartsWith("Index out", StringComparison.Ordinal) ? why.Substring(why.IndexOf(':') + 2)
            : why + " (Invalid replacement string: '" + replacement + "'. '$' should be escaped if you do not intend to use a backreference. Try using Matcher.quoteReplacement() for your argument)");
    }

    private static string Problem(Regex regex, string text)
    {
        var groups = regex.GetGroupNumbers().Length - 1;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\\')
            {
                if (++i == text.Length) return "character to be escaped is missing";
            }
            else if (text[i] == '$')
            {
                if (++i == text.Length) return "Illegal group reference: group index is missing";
                var c = text[i];
                if (char.IsAsciiDigit(c)) { if (c - '0' > groups) return "Index out of Bounds: No group " + c; }
                else if (c == '{')
                {
                    var end = text.IndexOf('}', i);
                    if (end < 0) return "named capturing group is missing trailing '}'";
                    var name = text.Substring(i + 1, end - i - 1);
                    if (regex.GroupNumberFromName(name) < 0) return "No group with name {" + name + "}";
                    i = end;
                }
                else return "Illegal group reference";
            }
        }
        return null;
    }

    // ---------- dates ----------

    internal static bool Leap(int year) => year % 4 == 0 && (year < 1582 || year % 100 != 0 || year % 400 == 0);

    internal static int DaysInMonth(int year, int month)
    {
        var total = year * 12L + month - 1;
        var y = (int)global::System.Math.Floor(total / 12.0);
        var m = (int)(total - y * 12L) + 1;
        return m == 2 ? (Leap(y) ? 29 : 28) : DateTime.DaysInMonth(2000, m);
    }

    internal static int WeekOfYear(DateTime t)
    {
        var saturday = t.Year == 9999 && t.DayOfYear > 358 ? t : t.AddDays(6 - (int)t.DayOfWeek);
        return saturday.Year > t.Year ? 1 : (t.DayOfYear - 1 + (int)new DateTime(t.Year, 1, 1).DayOfWeek) / 7 + 1;
    }
}
