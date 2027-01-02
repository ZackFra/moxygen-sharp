using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

internal static partial class SformulaHost
{
    private static readonly Regex ClockCall = new(@"\b(?:TIME)?NOW\(\)", RegexOptions.Compiled);

    // The clock travels beside the compiled formula, so NOW() costs no recompilation
    // and a cached result is only reused within the same millisecond.
    private static string WithClock(object request, string payload, ref string resultKey)
    {
        if (resultKey == null || request is not Dictionary<string, object> fields
            || !fields.TryGetValue("formula", out var text) || text is not string formula || !ClockCall.IsMatch(formula)) return payload;
        var now = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff", CultureInfo.InvariantCulture);
        var clock = "{\"clock\":\"" + now + "\",";
        resultKey = clock + resultKey.Substring(1);
        return clock + payload.Substring(1);
    }

    private const string Wide12CAdapter = @"
var moxygenClock = null;
if (moxygenSformulaInternals) {
  var moxygenNow = moxygenSformulaInternals.context.NOW;
  var moxygenTimeNow = moxygenSformulaInternals.context.TIMENOW;
  moxygenSformulaInternals.context.NOW = function () { return moxygenClock ? moxygenClock + '+0000' : moxygenNow(); };
  moxygenSformulaInternals.context.TIMENOW = function () { return moxygenClock ? moxygenClock.substring(11) + 'Z' : moxygenTimeNow(); };
}
";
}

internal static partial class Wide12CCompat
{
    // Numbers read from custom metadata carry at least the field's scale.
    internal static object Scaled(DescribeFieldResult field, object value)
    {
        if (value is not (decimal or int or long or double) || field?.Metadata == null
            || field.getType() is not (DisplayType.DOUBLE or DisplayType.PERCENT or DisplayType.CURRENCY)) return value;
        var scale = field.getScale();
        if (scale is <= 0 or > 18) return value;
        var number = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        return number.Scale >= scale ? value : decimal.Round(number + new decimal(0, 0, 0, false, (byte)scale), scale);
    }

    internal static object Default(DescribeFieldResult field, SObject record)
    {
        var value = FieldDefaults.Evaluate(field, record);
        return record?.ApiName?.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) == true ? Scaled(field, value) : value;
    }
}

public partial class SObject
{
    internal object QueriedFormula(object value) => value is Datetime stamp && QueriedFields != null ? stamp.WholeSecond() : value;

    internal void ScaleMetadataNumbers()
    {
        if (ApiName?.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) != true) return;
        foreach (var key in fields.Keys.ToArray())
            if (fields[key] is decimal or int or long or double && key.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
                fields[key] = Wide12CCompat.Scaled(SoqlCompat.Field(ApiName, key), fields[key]);
    }
}
