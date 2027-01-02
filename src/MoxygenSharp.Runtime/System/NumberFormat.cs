using System.Globalization;
using System.Text;

namespace Apex.System;

// Number.format() follows the running user's locale and shows at most three fraction digits.
internal static class NumberFormat
{
    private static readonly NumberFormatInfo Us = new() { NumberGroupSeparator = ",", NumberDecimalSeparator = ".", NegativeSign = "-", NumberGroupSizes = new[] { 3 } };

    public static string Format(double value)
    {
        if (double.IsNaN(value)) return "NaN";
        if (double.IsInfinity(value)) return (value < 0 ? Info().NegativeSign : "") + "∞";
        if (global::System.Math.Abs(value) < 7.9e28) return Format((decimal)value);
        return Render(value.ToString("F0", CultureInfo.InvariantCulture));
    }

    public static string Format(long value) => Render(value.ToString(CultureInfo.InvariantCulture));

    public static string Format(decimal value)
    {
        var rounded = decimal.Round(value, 3, MidpointRounding.ToEven);
        var text = rounded.ToString("0.###", CultureInfo.InvariantCulture);
        return Render(value < 0 && rounded == 0 ? "-0" : text);
    }

    private static string Render(string plain)
    {
        var info = Info();
        var negative = plain[0] == '-';
        if (negative) plain = plain[1..];
        var dot = plain.IndexOf('.');
        var whole = dot < 0 ? plain : plain[..dot];
        var sizes = info.NumberGroupSizes;
        var sb = new StringBuilder();
        var end = whole.Length;
        for (var g = 0; end > 0; g++)
        {
            var size = sizes.Length == 0 ? 0 : sizes[global::System.Math.Min(g, sizes.Length - 1)];
            var start = size == 0 ? 0 : global::System.Math.Max(0, end - size);
            if (sb.Length > 0) sb.Insert(0, info.NumberGroupSeparator);
            sb.Insert(0, whole[start..end]);
            end = start;
        }
        if (dot >= 0) sb.Append(info.NumberDecimalSeparator).Append(plain, dot + 1, plain.Length - dot - 1);
        return negative ? info.NegativeSign + sb : sb.ToString();
    }

    private static NumberFormatInfo Info()
    {
        var locale = UserInfo.getLocale();
        if (string.IsNullOrEmpty(locale) || locale == "en_US") return Us;
        try { return Wide17CLocale.Numbers(locale) ?? CultureInfo.GetCultureInfo(locale.Replace('_', '-')).NumberFormat; }
        catch (CultureNotFoundException) { return Us; }
    }
}
