namespace Apex.System;

// Adds custom fields declared in metadata to the built-in standard objects.
public static partial class SchemaCatalog
{
    private static readonly HashSet<string> ExtendedStandardObjects = new(StringComparer.OrdinalIgnoreCase);

    internal static bool HasStandardCustomFields(string apiName) =>
        apiName != null && ExtendedStandardObjects.Count > 0 && ExtendedStandardObjects.Contains(apiName);

    // Mutates the existing describe so tokens captured earlier stay valid.
    public static void RegisterStandardCustomFields(string apiName, FieldDef[] fields)
    {
        if (string.IsNullOrWhiteSpace(apiName) || fields == null || !Contains(apiName) || !Types.TryGetValue(apiName, out var type))
        {
            return;
        }

        var map = type.getDescribe().fields.getMap();
        foreach (var field in fields)
        {
            map.put(field.Name, new SObjectField(new DescribeFieldResult(field with { ObjectName = type.ToString() }, type)));
        }

        ExtendedStandardObjects.Add(type.ToString());
        FieldConstraints.Invalidate(type.ToString());
        LinkCustomChildRelationships();
        RollupRuntime.Index(type.ToString(), map.Values.Select(f => f.getDescribe().Definition));
    }
}

// Conversions used by the generated accessors for custom fields on standard objects.
public static class StandardCustomFieldAccess
{
    public static T Init<T>(T record, Action<T> assign) where T : SObject
    {
        assign(record);
        return record;
    }

    public static decimal? Number(object value) => value == null ? null : Convert.ToDecimal(ApexBoxing.Unbox(value));

    public static bool? Flag(object value) => ApexBoxing.Unbox(value) as bool? ?? (value is string text && bool.TryParse(text, out var flag) ? flag : null);

    public static ID Reference(object value) => value as ID ?? (value is string text && text.Length is 15 or 18 ? ID.valueOf(text) : null);

    public static string Text(object value) => value as string ?? value?.ToString();

    public static T Parent<T>(SObject record, string relationship) where T : SObject => record.getSObject(relationship) as T;

    public static List<T> Children<T>(SObject record, string relationship) where T : SObject
    {
        var records = record.getSObjects(relationship);
        if (records == null)
        {
            return new List<T>();
        }

        var result = new List<T>();
        foreach (var child in records)
        {
            result.add(child as T);
        }

        return result;
    }
}
