using System.Globalization;

namespace Apex.System;

// Apex converts a Double to a Decimal through the Double's shortest text form.
internal static class DoubleDecimal
{
    // java.math.BigDecimal.toString switches to scientific notation below 1E-6.
    public static string Text(decimal value)
    {
        var text = value.ToString(CultureInfo.InvariantCulture);
        if (value == 0) return value.Scale > 6 ? "0E-" + value.Scale : text;
        if (global::System.Math.Abs(value) >= 0.000001m) return text;
        var sign = text[0] == '-' ? "-" : "";
        var fraction = text[(text.IndexOf('.') + 1)..];
        var lead = 0;
        while (fraction[lead] == '0') lead++;
        var digits = fraction[lead..];
        return sign + digits[0] + (digits.Length > 1 ? "." + digits[1..] : "") + "E-" + (lead + 1);
    }

    public static decimal From(double value)
    {
        Wide19CCompat.CheckFinite(value);
        var fallback = (decimal)value;
        if (value == 0) return 0.0m;
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        var abs = global::System.Math.Abs(value);
        var e = text.IndexOf('E');
        if (abs >= 1e-3 && abs < 1e7)
        {
            if (e >= 0) return fallback;
            if (!text.Contains('.')) text += ".0";
            return decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        var mantissa = e >= 0 ? text[..e] : text;
        var exponent = e >= 0 ? int.Parse(text[(e + 1)..], CultureInfo.InvariantCulture) : 0;
        var negative = mantissa[0] == '-';
        if (negative) mantissa = mantissa[1..];
        var dot = mantissa.IndexOf('.');
        if (dot < 0) dot = mantissa.Length;
        var digits = mantissa.Replace(".", "");
        var lead = 0;
        while (lead < digits.Length - 1 && digits[lead] == '0') lead++;
        digits = digits[lead..].TrimEnd('0');
        exponent += dot - lead - 1;
        var fraction = global::System.Math.Max(1, digits.Length - 1);
        var scale = fraction - exponent;
        if (scale > 28) return fallback;
        if (!decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return fallback;
        if (scale <= 0) return parsed;
        var rounded = decimal.Round(parsed, scale);
        return rounded + new decimal(0, 0, 0, false, (byte)scale);
    }
}
