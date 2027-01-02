using System.Text.RegularExpressions;

namespace Apex.System;

// Apex throws when code reads a field that the query behind a row did not select.
public partial class SObject
{
    private HashSet<string> selected;
    private static readonly Regex PlainPath = new(@"^[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*$", RegexOptions.Compiled);

    internal static void TrackSelected(string soql, IEnumerable<SObject> rows)
    {
        if (rows == null || !rows.Any() || Environment.GetEnvironmentVariable("MOXYGEN_LENIENT_FIELDS") == "1") return;
        var shape = SoqlCompat.Parse(ProjectNamespace.LocalQuery(soql));
        if (shape == null || shape.Has("GROUP BY")) return;
        var target = shape.From;
        if (SoqlCompat.FieldsOf(target) == null || target.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase)) return;
        var names = new HashSet<string>(ProjectNamespace.Comparer) { "Id" };
        foreach (var item in SoqlCompat.Split(shape.Select))
        {
            var text = W23BUnwrapped(item.Trim());
            if (text.StartsWith('(') && Regex.IsMatch(text, @"^\(\s*select\b", RegexOptions.IgnoreCase)) { NoteChildren(names, text); continue; }
            if (!PlainPath.IsMatch(text)) { W23BTrackNamedParents(shape, rows); return; }
            var parts = text.Split('.');
            if (parts.Length > 1 && SoqlCompat.Same(parts[0], target)) { names.Add(parts[1]); continue; }
            if (parts.Length == 1)
            {
                var field = SoqlCompat.Field(target, text);
                if (field == null || field.getType() is DisplayType.LOCATION) return;
                names.Add(text);
                continue;
            }
            var rel = SoqlCompat.Relationship(target, parts[0]);
            if (rel != null) names.Add(rel.getName());
            else names.Add(parts[0].EndsWith("__r", StringComparison.OrdinalIgnoreCase) ? parts[0][..^1] + "c" : parts[0] + "Id");
        }

        foreach (var row in rows)
            if (row != null && SoqlCompat.Same(row.ApiName, target) && !ReferenceEquals(row, SoqlCompat.Stored(row.GetStoredField("Id"))))
            {
                row.selected = names;
                row.TrackRelated(soql);
            }
        W23BShareParents(rows);
    }

    // A selected field counts as set even when its value is null.
    public bool UserIsSet(string field) => field == null ? W24BUnknownSet(null) : W23BAggregateSet(field) || !W23BHidesLink(field) && isSet(field) || FieldOrder?.ListsAddress(field) == true || selected != null && field != null && selected.Contains(field) && stripped?.Contains(field) != true || RelatedSet(field) || Wide23DAccessorHas(field) || W24BUnknownSet(field);
    public bool UserIsSet(SObjectField field) => field.getDescribe().getName() is var n && (W23BAggregateSet(n) || !W23BHidesLink(n) && isSet(n) || FieldOrder?.ListsAddress(n) == true || selected != null && n != null && selected.Contains(n) && stripped?.Contains(n) != true || RelatedSet(n) || Wide23DAccessorHas(n));

    // Reads made by the engine itself are exempt.
    internal object Peek(string field)
    {
        if (selected == null) return get(field);
        var held = selected;
        selected = null;
        try { return get(field); }
        finally { selected = held; }
    }

    private void CheckSelected(string field)
    {
        if (SecurityRuntime.InEngine || selected.Contains(field) || fields.ContainsKey(field)) return;
        var describe = SoqlCompat.Field(ApiName, field);
        if (describe == null || describe.getType() is DisplayType.ADDRESS or DisplayType.LOCATION) return;
        throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{describe.getName()}");
    }
}
