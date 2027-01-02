using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Apex.System;

// JSON.serialize writes doubles the way Java's Double.toString does.
internal sealed class DoubleFormat : JsonConverter<double>
{
    internal static readonly JsonSerializerOptions Options = new() { Converters = { new DoubleFormat() }, Encoder = global::System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public override double Read(ref Utf8JsonReader reader, global::System.Type type, JsonSerializerOptions options) => reader.GetDouble();

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) writer.WriteNumberValue(value);
        else writer.WriteRawValue(Format(value), true);
    }

    internal static string Text(double value) => double.IsNaN(value) ? "NaN" : double.IsInfinity(value) ? (value < 0 ? "-Infinity" : "Infinity") : Format(value);

    internal static string Format(double value)
    {
        var abs = global::System.Math.Abs(value);
        if (abs == 0 || (abs >= 1e-3 && abs < 1e7))
        {
            var plain = value.ToString("R", CultureInfo.InvariantCulture);
            return plain.Contains('.') ? plain : plain + ".0";
        }

        var shortest = value.ToString("R", CultureInfo.InvariantCulture);
        var digits = shortest.Split('E')[0].Replace("-", "").Replace(".", "").TrimStart('0').TrimEnd('0');
        int exponent;
        if (shortest.Contains('E')) exponent = int.Parse(shortest.Split('E')[1], CultureInfo.InvariantCulture);
        else
        {
            var fixedParts = shortest.TrimStart('-').Split('.');
            exponent = fixedParts[0] != "0" ? fixedParts[0].Length - 1 : -(fixedParts[1].Length - fixedParts[1].TrimStart('0').Length + 1);
        }
        var fraction = digits.Length > 1 ? digits.Substring(1) : "0";
        return (value < 0 ? "-" : "") + digits[0] + "." + fraction + "E" + exponent.ToString(CultureInfo.InvariantCulture);
    }
}
