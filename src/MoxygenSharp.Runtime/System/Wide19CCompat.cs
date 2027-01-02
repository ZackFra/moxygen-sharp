using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

// Numeric behavior observed on a Salesforce org.
internal static class Wide19CCompat
{
    private const string NullArg = "Argument cannot be null.";
    private const decimal Two64 = 18446744073709551616m;
    private static readonly Regex WholeShape = new(@"^([+-]?[0-9]+)\.0*\z", RegexOptions.Compiled);

    internal static NullPointerException Null() => new(NullArg);
    internal static int A(ApexInteger x) => x is null ? throw Null() : x.v;
    internal static long A(ApexLong x) => x is null ? throw Null() : x.v;
    internal static double A(ApexDouble x) => x is null ? throw Null() : x.v;
    internal static decimal A(ApexDecimal x) => x is null ? throw Null() : x.v;
    internal static T A<T>(T? x) where T : struct => x ?? throw Null();

    // Out-of-range values keep their low 64 bits, as java.math.BigDecimal.longValue does.
    internal static long ToLong(decimal value)
    {
        var whole = decimal.Truncate(value);
        if (whole >= long.MinValue && whole <= long.MaxValue) return (long)whole;
        return unchecked((long)(ulong)((whole % Two64 + Two64) % Two64));
    }

    internal static int ToInt(decimal value) => Apex.ApexSharp.Extensions.PrimitiveExtensions.intValue(value);

    internal static long Round(decimal value) => ToLong(decimal.Round(value, 0, MidpointRounding.ToEven));
    internal static long Round(decimal value, RoundingMode mode) => ToLong(DecimalMath.SetScale(value, 0, mode));

    // Double.round follows java.lang.Math.round: ties go toward positive infinity.
    internal static long Round(double value)
    {
        if (double.IsNaN(value)) return 0;
        var floor = global::System.Math.Floor(value);
        return (long)(value - floor >= 0.5 ? floor + 1 : floor);
    }

    internal static int MathRound(double value)
    {
        var r = (long)DecimalMath.Round(value);
        if (r < int.MinValue || r > int.MaxValue) throw new MathException("Integer overflow: " + r.ToString(CultureInfo.InvariantCulture));
        return (int)r;
    }

    internal static double Sqrt(double v) => v < 0 ? throw new MathException("Negative argument: " + DoubleFormat.Text(v)) : global::System.Math.Sqrt(v);
    internal static double Asin(double v) => v < -1 || v > 1 ? throw new MathException("Invalid argument") : global::System.Math.Asin(v);
    internal static double Acos(double v) => v < -1 || v > 1 ? throw new MathException("Invalid argument") : global::System.Math.Acos(v);
    internal static double Signum(double v) => double.IsNaN(v) ? v : global::System.Math.Sign(v);
    internal static double Rint(double v) => global::System.Math.Round(v, MidpointRounding.ToEven) + 0.0;

    // Mixed Double and Decimal comparisons convert the Double first.
    internal static decimal Mix(double v) => double.IsFinite(v) ? (decimal)v : DoubleDecimal.From(v);
    internal static decimal Pick(double v) => global::System.Math.Abs(v) < 7.9e28 ? DoubleDecimal.From(v) : Mix(v);

    internal static void CheckFinite(double v)
    {
        if (!double.IsFinite(v)) throw new MathException("Cannot represent Double '" + DoubleFormat.Text(v) + "' as a Decimal");
    }

    internal static bool Same(object a, object b)
    {
        a = ApexBoxing.Unbox(a);
        b = ApexBoxing.Unbox(b);
        if (a == null || b == null) return a == null && b == null;
        if (a.GetType() != b.GetType() && a is int or long or decimal or double && b is int or long or decimal or double) return Apex.ApexSharp.Extensions.ApexEquals.Eq(a, b);
        return ApexValues.Same(a, b);
    }

    internal static int Hash(object v)
    {
        v = ApexBoxing.Unbox(v);
        return v is decimal or double ? Wide9MCompat.Hash(v) : ApexValues.InstanceHash(v);
    }

    // Java parsers accept any Unicode decimal digit.
    private static string Digits(string text)
    {
        char[] chars = null;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c < 128 || !char.IsDigit(c)) continue;
            chars ??= text.ToCharArray();
            chars[i] = (char)('0' + (int)char.GetNumericValue(c));
        }
        return chars == null ? text : new string(chars);
    }

    private static TypeException Bad(string kind, object v) => new("Invalid " + kind + ": " + v switch
    {
        bool b => b ? "true" : "false",
        Date d => d.toDateTime().ToString("ddd MMM dd '00:00:00 GMT' yyyy", CultureInfo.InvariantCulture),
        _ => Convert.ToString(v, CultureInfo.InvariantCulture)
    });

    private static string Checked(string text, string kind)
    {
        if (text.Length > 0 && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1])) || text.Contains(',')) throw Bad(kind, text);
        return Digits(text);
    }

    private static string Whole(string text)
    {
        if (text.IndexOf('.') < 0) return text;
        var m = WholeShape.Match(text);
        return m.Success ? m.Groups[1].Value : text;
    }

    internal static int Integer(string text) =>
        int.TryParse(Whole(Checked(text, "integer")), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : throw Bad("integer", text);

    internal static int Integer(object value) => ApexBoxing.Unbox(value) switch
    {
        null => 0,
        string s => Integer(s),
        int i => i,
        long l => unchecked((int)l),
        decimal m => ToInt(m),
        double d => (int)d,
        float f => (int)f,
        bool or Enum or Date => throw Bad("integer", ApexBoxing.Unbox(value)),
        var o => global::Apex.System.Integer.valueOf(o)
    };

    internal static int AssignedInteger(object v) => v is long or decimal or double or float or bool ? Integer(v) : v is string s ? AssignedInteger(s) : global::Apex.System.Integer.valueOf(v);

    internal static int AssignedInteger(string s)
    {
        if (s == null) return global::Apex.System.Integer.valueOf(s);
        var t = Digits(s);
        if (t.EndsWith('.') && WholeShape.Match(t) is { Success: true } m) t = m.Groups[1].Value;
        return t == s ? global::Apex.System.Integer.valueOf(s) : int.TryParse(Whole(t), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : throw Bad("integer", s);
    }

    internal static long Long(object value)
    {
        var raw = ApexBoxing.Unbox(value);
        if (raw is string s)
            return long.TryParse(Whole(Checked(s, "long")), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : throw Bad("long", s);
        return global::Apex.System.Long.valueOf(OrgCCompat.Whole(value));
    }

    internal static decimal Decimal(object value)
    {
        if (value is not string s) return global::Apex.System.Decimal.valueOf(value);
        var t = Checked(s, "decimal");
        return decimal.TryParse(t, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out var v) ? v : throw Bad("decimal", s);
    }

    internal static double Double(object value)
    {
        var raw = ApexBoxing.Unbox(value);
        if (raw is bool or Enum or Date) throw Bad("double", raw);
        return Wide8CCompat.ParseDouble(value);
    }
}
