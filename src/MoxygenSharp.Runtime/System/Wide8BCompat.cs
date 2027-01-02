namespace Apex.System;

public static class Wide8BCompat
{
    // Apex treats an AggregateResult as an SObject.
    internal static bool IsRecordView<T>(object value) =>
        value is AggregateResult ? typeof(T) == typeof(SObject)
        : value is SObject { ApiName: "AggregateResult" } && typeof(T) == typeof(AggregateResult);

    internal static object RecordView<T>(object value) =>
        value is AggregateResult a && typeof(T) == typeof(SObject) ? (SObject)a
        : value is SObject { ApiName: "AggregateResult" } s && typeof(T) == typeof(AggregateResult) ? AggregateResult.From(s)
        : Wide13BSoql.Cast<T>(value);

    internal static SObjectException UnknownColumn(string field) => new($"Invalid field {field} for AggregateResult");

    // Setup records that predate the test run.
    public static void StampSetup(SObject record)
    {
        var created = Datetime.newInstance(1577836800000L);
        record.PutInternal("CreatedDate", created);
        record.PutInternal("LastModifiedDate", created);
        record.PutInternal("SystemModstamp", created);
        record.PutInternal("CreatedById", SecurityRuntime.DefaultUserId);
        record.PutInternal("LastModifiedById", SecurityRuntime.DefaultUserId);
    }
}

public partial class AggregateResult
{
    // True when every selected column is present, including those with a null value.
    internal bool Complete;

    public object UserGet(string field)
    {
        var value = Find(field);
        if (value == null && Complete && field != null && !SoqlCompat.Same(field, "Id") && !values.ContainsKey(field) && !values.Keys.Any(k => SoqlCompat.Same(k, field))) throw Wide8BCompat.UnknownColumn(field);
        return value;
    }
}

public partial class SObject
{
    internal bool CompleteAggregate;

    public object UserGet(string field)
    {
        if (CompleteAggregate && field != null && !SoqlCompat.Same(field, "Id") && !fields.ContainsKey(ProjectNamespace.Local(field))) throw Wide8BCompat.UnknownColumn(field);
        CheckNameField(field);
        return UserRead(field);
    }
}

public static partial class Wide7BCompat
{
    internal static bool IsPhantom(string name) => Phantoms.Count > 0 && name != null && Phantoms.Contains(name);
}

// Custom address fields always use the country and state picklists.
public static partial class StateCountryPicklists
{
    private static Table fallback;
    private static Table Lists => table ?? (fallback ??= Build(null));

    private static int CustomKind(FieldDef f, out string prefix)
    {
        prefix = null;
        var n = f.Name;
        if (n == null || f.Type != DisplayType.PICKLIST || !n.EndsWith("Code__s", StringComparison.OrdinalIgnoreCase)) return 0;
        var kind = n.EndsWith("__CountryCode__s", StringComparison.OrdinalIgnoreCase) ? 1 : n.EndsWith("__StateCode__s", StringComparison.OrdinalIgnoreCase) ? 2 : 0;
        if (kind > 0) prefix = n[..^(kind == 1 ? 14 : 12)];
        return kind;
    }
}

public static partial class RecordTypeCatalog
{
    // Setup objects cannot have record types, so queries return no rows for them.
    private static readonly HashSet<string> Untyped = new(("User Profile PermissionSet PermissionSetAssignment PermissionSetGroup UserRole Group GroupMember " +
        "Organization RecordType ApexClass ApexTrigger ApexPage ApexComponent StaticResource BusinessHours CronTrigger AsyncApexJob").Split(' '), StringComparer.OrdinalIgnoreCase);

    public static bool Queryable(RecordTypeDef info) => !info.Master || !Untyped.Contains(info.ObjectName ?? "");
}
