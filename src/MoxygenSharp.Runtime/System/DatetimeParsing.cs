using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

// Strict Datetime.valueOf parsing used by transpiled user code.
public static partial class ApexDatetimeParse
{
    private static readonly Regex Shape = new(@"^\s*(\d{4})-(\d{1,2})-(\d{1,2}) +(\d{1,2}):(\d{1,2}):(\d{1,2})", RegexOptions.Compiled);

    public static Datetime Local(object value) => ApexBoxing.Unbox(value) == null ? null : Parse(value, true);
    public static Datetime Gmt(object value) => Parse(value, false);

    private static Datetime Parse(object value, bool local)
    {
        value = ApexBoxing.Unbox(value) ?? throw new NullPointerException("Argument cannot be null.");
        if (value is not string text) return Datetime.valueOf(value);
        var m = Shape.Match(text);
        if (!m.Success) throw new TypeException("Invalid date/time: " + text);
        int N(int i) => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
        var parsed = Datetime.newInstanceGmt(N(1), N(2), N(3), N(4), N(5), N(6));
        return local ? UserClock.FromLocal(parsed) : parsed;
    }
}
