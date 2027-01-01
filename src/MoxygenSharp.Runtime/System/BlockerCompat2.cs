namespace Apex.System;

public static partial class ApexValueExtensions
{
    public static decimal setScale(this ApexDecimal value, int scale, RoundingMode? mode) => setScale(value, scale, ApexEnumMethods.Required(mode));
    public static decimal divide(this ApexDecimal value, decimal divisor, int scale, RoundingMode? mode) => divide(value, divisor, scale, ApexEnumMethods.Required(mode));
    public static decimal round(this ApexDecimal value, RoundingMode? mode) => round(value, ApexEnumMethods.Required(mode));
}

public static class NullableEnumExtensions
{
    public static decimal setScale(this decimal value, int scale, RoundingMode? mode) => DecimalMath.SetScale(value, scale, ApexEnumMethods.Required(mode));
    public static decimal divide(this decimal value, decimal divisor, int scale, RoundingMode? mode) => DecimalMath.Divide(value, divisor, scale, ApexEnumMethods.Required(mode));
    public static decimal round(this decimal value, RoundingMode? mode) => DecimalMath.SetScale(value, 0, ApexEnumMethods.Required(mode));
}

public partial class AggregateResult
{
    public Map<string, object> UserPopulatedFields() => getPopulatedFieldsAsMap();

    internal static AggregateResult From(SObject record)
    {
        var result = new AggregateResult();
        foreach (var field in record.getPopulatedFieldsAsMap()) result.put(field.Key, field.Value);
        return result;
    }

    // Apex treats AggregateResult as an SObject.
    public static implicit operator SObject(AggregateResult result)
    {
        if (result == null) return null;
        var record = new Apex.SObjects.AggregateResultSObject();
        foreach (var field in result.values) record.put(field.Key, field.Value);
        return record;
    }
}

public partial class List<T>
{
    // Messaging.sendEmail hands back an array, which Apex code may hold as a List.
    public static implicit operator List<T>(Messaging.SendEmailResult[] results)
    {
        if (results == null) return null;
        var list = new List<T>();
        foreach (var r in results) list.add((T)(object)r);
        return list;
    }
}
