using System.Text.RegularExpressions;

namespace Apex.System;

internal sealed partial class Wide19MOrder
{
    internal bool TracksRelated => !InHashOrder && Names is { Length: > 0 } && Sources == null && Target != null;
    internal bool Tracks(string field) => Chosen.Contains(field) || Parts?.Contains(field) == true;
    internal string Owner => Target;
    internal bool Selects(string rel) => Parents?.ContainsKey(rel) == true || Implied?.Contains(rel) == true;

    // Polymorphic parents such as Owner get an order for the type of the row found.
    internal Wide19MOrder PolyOrder(string rel, string type, string[] paths) =>
        Implied?.Contains(rel) == true && ParentOrder(rel) == null && type != null && SoqlCompat.FieldsOf(type) != null ? Parent(null, rel, new List<string>(paths), type) : null;
}

public partial class SObject
{
    // The select list behind a parent or child row.
    private Wide19MOrder related;

    private void TrackRelated(string soql)
    {
        if (FieldOrder is not { TracksRelated: true } order) return;
        TrackBelow(order);
        if (parents.Count == 0 || selected is not { Count: > 0 }) return;
        foreach (var (name, parent) in parents)
        {
            if (parent == null || parent.FieldOrder != null || !order.Selects(name) || parent.ApiName == null || !parent.ApiName.Equals("User")) continue;
            var paths = Regex.Matches(SoqlCompat.Parse(soql)?.Select ?? "", @"(?<![\w.])" + Regex.Escape(name) + @"\.([\w.]+)", RegexOptions.IgnoreCase).Select(m => m.Groups[1].Value).ToArray();
            if (paths.Length > 0 && order.PolyOrder(name, parent.ApiName, paths) is { } p) parent.related = p;
        }
    }

    // Reading a parent whose lookup the query left out fails in Apex.
    internal void CheckParentSelected(string name)
    {
        if (w23bNamedParents != null) { W23BCheckNamedParent(name); return; }
        if (selected == null && related == null || name == null || SecurityRuntime.InEngine || parents.ContainsKey(name)) return;
        if (FieldOrder is { } order && (!order.TracksRelated && related == null || order.Selects(name))) return;
        if (related != null && related.Selects(name)) return;
        var key = name.EndsWith("__r", StringComparison.OrdinalIgnoreCase) ? name[..^3] + "__c" : name + "Id";
        if (selected != null && FieldOrder is { TracksRelated: true } || selected == null && related != null) { W23BRefuseParent(name); return; }
        if (fields.ContainsKey(key) || (selected != null ? selected.Contains(key) : related.Tracks(key))) return;
        var rel = SoqlCompat.Field(ApiName, key);
        if (rel == null || rel.getType() != DisplayType.REFERENCE || !ReadByUser()) return;
        throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{rel.getRelationshipName() ?? name}");
    }

    private void TrackBelow(Wide19MOrder order)
    {
        if (order.HasParents)
            foreach (var (name, parent) in parents)
                if (parent != null && order.ParentOrder(name) is { } p) parent.MarkRelated(p);
        if (order.Children != null)
            foreach (var (name, list) in children)
                if (list != null && order.Children.TryGetValue(name, out var child))
                    foreach (var row in list) row?.MarkRelated(child.Order);
    }

    private void MarkRelated(Wide19MOrder order)
    {
        if (!order.TracksRelated || !ReferenceEquals(FieldOrder, order) || !SoqlCompat.Same(order.Owner, ApiName) || NamedType != null) return;
        if (ApiName.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase)) return;
        related = order;
        TrackBelow(order);
    }

    internal void CopyRelated(SObject source) { related = source.related; W23BCopyNamedParents(source); }

    private void CheckRelated(string field)
    {
        W23BCheckLink(field);
        if (SecurityRuntime.InEngine || related.Tracks(field) || fields.ContainsKey(field)) return;
        var describe = SoqlCompat.Field(ApiName, field);
        if (describe == null || describe.getType() is DisplayType.ADDRESS or DisplayType.LOCATION || !ReadByUser()) return;
        throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{describe.getName()}");
    }

    private bool RelatedSet(string field) => related != null && field != null && !W23BHidesLink(field) && related.Chosen.Contains(field) && stripped?.Contains(field) != true;
}
