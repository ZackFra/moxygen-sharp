namespace Apex.System;

public static partial class ApexValueExtensions
{
    public static decimal setScale(this ApexDecimal value, int scale, RoundingMode? mode) => setScale(value, scale, ApexEnumMethods.Required(mode));
    public static decimal divide(this ApexDecimal value, decimal divisor, int scale, RoundingMode? mode) => divide(value, divisor, scale, ApexEnumMethods.Required(mode));
    public static decimal round(this ApexDecimal value, RoundingMode? mode) => round(value, ApexEnumMethods.Required(mode));
}

public static class NullableEnumExtensions
{
    public static decimal setScale(this decimal value, int scale, RoundingMode? mode) => DecimalMath.SetScale(value, Wide15ADecimal.CheckScale(scale), ApexEnumMethods.Required(mode));
    public static decimal divide(this decimal value, decimal divisor, int scale, RoundingMode? mode) => DecimalMath.Divide(value, divisor, Wide15ADecimal.CheckScale(scale), ApexEnumMethods.Required(mode));
    public static decimal round(this decimal value, RoundingMode? mode) => DecimalMath.SetScale(value, 0, ApexEnumMethods.Required(mode));
}

public partial class AggregateResult
{
    public Map<string, object> UserPopulatedFields() => Wide12BColumns.Shown(Columns, getPopulatedFieldsAsMap());

    internal static AggregateResult From(SObject record)
    {
        var result = new AggregateResult { Complete = record.CompleteAggregate, Columns = record.Columns };
        foreach (var field in record.getPopulatedFieldsAsMap()) result.put(field.Key, field.Value);
        return result;
    }

    public static explicit operator AggregateResult(SObject record) =>
        record == null ? null : record is Apex.SObjects.AggregateResultSObject || record.ApiName == "AggregateResult" ? From(record) : throw new TypeException($"Invalid conversion from runtime type {record.ApiName} to AggregateResult");

    // Apex treats AggregateResult as an SObject.
    public static implicit operator SObject(AggregateResult result)
    {
        if (result == null) return null;
        var record = new Apex.SObjects.AggregateResultSObject { CompleteAggregate = result.Complete, Columns = result.Columns };
        foreach (var field in result.values) record.put(field.Key, field.Value);
        return record;
    }
}

public partial class List<T>
{
    public static implicit operator List<T>(List<Messaging.SingleEmailMessage> source) => source == null ? null : new List<T>(source.Select(x => (T)(object)x));
    public static implicit operator List<T>(List<Messaging.MassEmailMessage> source) => source == null ? null : new List<T>(source.Select(x => (T)(object)x));

    // Messaging errors are Database.Error values in Apex.
    public static implicit operator List<T>(List<Messaging.SendEmailError> errors)
    {
        if (errors == null) return null;
        var list = new List<T>();
        foreach (var e in errors) list.add((T)(object)e);
        return list;
    }

    // Messaging.sendEmail hands back an array, which Apex code may hold as a List.
    public static implicit operator List<T>(Messaging.SendEmailResult[] results)
    {
        if (results == null) return null;
        var list = new List<T>();
        foreach (var r in results) list.add((T)(object)r);
        return list;
    }
}
