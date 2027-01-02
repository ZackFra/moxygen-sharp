namespace Apex.System;

// Facts about the columns of a queried row that its values alone do not carry.
internal sealed class Wide12BColumns
{
    private HashSet<string> decimals, hidden;

    internal static void Sum(ref Wide12BColumns columns, string name) => ((columns ??= new()).decimals ??= new(StringComparer.OrdinalIgnoreCase)).Add(name);
    internal static void Hide(ref Wide12BColumns columns, string name) => ((columns ??= new()).hidden ??= new(StringComparer.OrdinalIgnoreCase)).Add(name);

    internal static object Cast(Wide12BColumns columns, string name, object value, string to) =>
        value != null && name != null && columns?.decimals?.Contains(name) == true
            ? throw new TypeException("Invalid conversion from runtime type Decimal to " + to) : value;

    internal static Map<string, object> Shown(Wide12BColumns columns, Map<string, object> map)
    {
        if (columns?.hidden != null)
            foreach (var name in columns.hidden) if (map.ContainsKey(name) && map.get(name) == null) map.remove(name);
        return map;
    }
}

public partial class AggregateResult
{
    internal Wide12BColumns Columns;
    public object CastToInteger(string field) => Wide12BColumns.Cast(Columns, field, UserGet(field), "Integer");
    public object CastToLong(string field) => Wide12BColumns.Cast(Columns, field, UserGet(field), "Long");
}

public partial class SObject
{
    internal Wide12BColumns Columns;
    public object CastToInteger(string field) => Wide12BColumns.Cast(Columns, field, UserGet(field), "Integer");
    public object CastToLong(string field) => Wide12BColumns.Cast(Columns, field, UserGet(field), "Long");

    // The concrete type behind a Name row read through TYPEOF.
    internal string NamedType;
    private HashSet<string> nameFields;

    internal Map<string, object> JsonFields() => Arranged(Wide12BColumns.Shown(Columns, HideNullFields && NamedType != null ? WithoutNulls(getPopulatedFieldsAsMap()) : getPopulatedFieldsAsMap()));

    internal void TrackName(HashSet<string> chosen) => nameFields = chosen;

    internal void CheckNameField(string field)
    {
        if (nameFields == null || field == null || nameFields.Contains(field) || fields.ContainsKey(field) || field.Contains('.')) return;
        var known = Wide12BSoql.NameField(field);
        if (known == null) throw new SObjectException($"Invalid field {field} for Name");
        throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: Name.{known}");
    }

    internal void CopyCloneMark(SObject from) { cloned = from.cloned; w24bCloneSource = from.w24bCloneSource; }

    internal bool ErrorsRefused;
}

public static partial class SoqlAggregate
{
    private sealed partial class Expr { public bool Labeled; }

    private static void NoteColumn(AggregateResult result, Expr e)
    {
        if (e.Formatted) return;
        if (e.Fn is "sum" or "avg") Wide12BColumns.Sum(ref result.Columns, e.Alias);
        else if (e.Labeled && result.Find(e.Alias) == null) Wide12BColumns.Hide(ref result.Columns, e.Alias);
    }
}

public partial class Database
{
    // File links stay with the losing record, although the merge result lists them.
    private static bool KeepsMergeChild(string objectName, SObject child, Set<ID> seen, List<ID> updated)
    {
        if (SoqlCompat.Same(objectName, "ContentDocumentLink"))
        {
            if (seen.add(child.Id)) updated.add(child.Id);
            return true;
        }
        return SoqlCompat.Same(objectName, "ContentVersion") || SoqlCompat.Same(objectName, "ContentDocument") || SoqlCompat.Same(objectName, "AttachedContentDocument");
    }
}
