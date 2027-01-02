using System.Text.RegularExpressions;

namespace Apex.System;

// The order in which Apex lists the fields of a queried row: the select list order, with an
// implicit Id after the plain fields (or at the first subquery). Subquery rows lead with the
// foreign key and Id.
internal sealed partial class Wide19MOrder
{
    private static readonly Regex Path = new(@"^[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*$", RegexOptions.Compiled);
    private static readonly Regex Wrapped = new(@"^(?:toLabel|format|convertCurrency|convertTimezone)\s*\(\s*([A-Za-z_][\w.]*)\s*\)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Sub = new(@"^\(\s*(select\b.*)\)$", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    internal string[] Names;
    internal HashSet<string> Chosen;
    private string Target;
    private bool HideFormulas, HideAccount;
    internal Dictionary<string, (Wide19MOrder Order, string Key)> Children;

    internal static Wide19MOrder Of(string soql, string target = null, string key = null)
    {
        var shape = SoqlCompat.Parse(SoqlCompat.ExpandedFields(soql, target));
        if (shape == null || shape.Has("GROUP BY")) return null;
        target ??= shape.From;
        var schema = SoqlCompat.FieldsOf(target);
        if (schema == null) return null;
        var order = new Wide19MOrder { Chosen = new(ProjectNamespace.Comparer) };
        var names = new List<string>();
        void Add(string n) { if (order.Chosen.Add(n)) names.Add(n); }
        if (key != null) { Add(key); Add("Id"); }
        var subAt = -1;
        foreach (var item in SoqlCompat.Split(shape.Select))
        {
            var text = item.Trim();
            if (Sub.Match(text) is { Success: true } sub)
            {
                if (subAt < 0) subAt = names.Count;
                var inner = SoqlCompat.Parse(sub.Groups[1].Value);
                var child = inner == null ? null : SoqlCompat.Child(target, inner.From);
                var link = child?.getField()?.getDescribe().getName();
                if (link == null) continue;
                var nested = Of(sub.Groups[1].Value, child.getChildSObject().getDescribe().getName(), link);
                if (nested != null) (order.Children ??= new(ProjectNamespace.Comparer))[inner.From] = (nested, link);
                continue;
            }
            if (Wrapped.Match(text) is { Success: true } call) text = call.Groups[1].Value;
            else if (text.Contains('(') && Aliased.Match(text) is { Success: true } aliased)
            {
                (order.Sources ??= new(ProjectNamespace.Comparer)).Add(aliased.Groups[1].Value);
                continue;
            }
            if (!Path.IsMatch(text)) return null;
            var parts = text.Split('.');
            var at = parts.Length > 1 && (SoqlCompat.Same(parts[0], shape.Alias) || SoqlCompat.Same(parts[0], shape.From)) ? 1 : 0;
            if (parts.Length == at + 1)
            {
                var field = schema.get(parts[at])?.getDescribe();
                if (field == null) return null;
                Add(field.getName());
                continue;
            }
            var rel = SoqlCompat.Relationship(target, parts[at]);
            if (rel == null && SoqlCompat.Same(parts[at], "UserRecordAccess")) continue;
            if (rel == null) return null;
            order.NoteImplied(rel.getName());
            order.NoteParent(parts[at], string.Join(".", parts, at + 1, parts.Length - at - 1));
            Add(rel.getName());
        }
        if (!order.Chosen.Contains("Id"))
        {
            order.Chosen.Add("Id");
            names.Insert(subAt < 0 ? names.Count : subAt, "Id");
        }
        order.Names = names.ToArray();
        order.W23BNoteLink(target, key, shape);
        order.Finish(target, schema, names);
        if (key == null)
        {
            order.Target = target;
            order.HideFormulas = true;
            order.HideAccount = (SoqlCompat.Same(target, "Task") || SoqlCompat.Same(target, "Event")) && !order.Chosen.Contains("AccountId");
        }
        return order;
    }

    internal Map<string, object> Arrange(Map<string, object> map)
    {
        if (InHashOrder) return HashArranged(map);
        if (HideNulls || Implied != null || Sources != null || Addresses != null) return ArrangeListed(map);
        var shown = new Map<string, object>();
        shown.EnsureCapacity(map.Count);
        foreach (var n in Names) if (map.TryGetValue(n, out var v)) shown.put(n, v);
        foreach (var pair in map)
            if (!Chosen.Contains(pair.Key) && !Hidden(pair.Key)) shown.put(pair.Key, pair.Value);
        return shown;
    }

    // The engine fills every formula and the activity account; Apex lists only the selected ones.
    private bool Hidden(string name) =>
        HideAccount && SoqlCompat.Same(name, "AccountId")
        || HideFormulas && name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && FormulaRuntime.FlowField(Target, name)?.isCalculated() == true;

    internal Wide19MOrder Recalculated()
    {
        if (!HideFormulas) return this;
        var copy = (Wide19MOrder)MemberwiseClone();
        copy.HideFormulas = false;
        return copy;
    }
}

public partial class SObject
{
    internal Wide19MOrder FieldOrder;

    internal static void OrderQueried(string soql, List<SObject> rows)
    {
        if (rows.Count == 0 || rows[0] == null || rows[0].ApiName == null || rows[0].ApiName == "AggregateResult") return;
        var local = ProjectNamespace.LocalQuery(soql);
        var order = Wide19MOrder.Of(local, rows[0].ApiName) ?? Wide19MOrder.Loose(local, rows[0].ApiName);
        if (order == null) return;
        foreach (var row in rows) row?.Adopt(order);
    }

    private void Adopt(Wide19MOrder order)
    {
        var id = GetStoredField("Id");
        if (id == null || ReferenceEquals(this, SoqlCompat.Stored(id))) return;
        FieldOrder = order;
        AdoptParents(order);
        if (order.Children == null) return;
        foreach (var (name, list) in children)
        {
            if (list == null || !order.Children.TryGetValue(name, out var child)) continue;
            foreach (var row in list)
            {
                if (row == null) continue;
                if (!row.fields.ContainsKey(child.Key) && SoqlCompat.Stored(row.GetStoredField("Id"))?.GetStoredField(child.Key) is { } link
                    && SoqlCompat.Same(Convert.ToString(link), Convert.ToString(id)))
                    row.PutInternal(child.Key, link);
                row.Adopt(child.Order);
            }
        }
    }

    private Map<string, object> Arranged(Map<string, object> map) => FieldOrder == null || HideNullFields ? map : FieldOrder.Arrange(map);

    internal void ShowRecalculated() { if (FieldOrder != null) FieldOrder = FieldOrder.Recalculated(); }
}

public static class Wide19MCompat
{
    public static void SeedUser(SObject r) => StandardRecordDefaults.SeedUser(r);
}

internal static partial class StandardRecordDefaults
{
    public static void SeedUser(SObject r)
    {
        Fill(r, "CommunityNickname", "local");
        Fill(r, "DigestFrequency", "D");
        Fill(r, "ReceivesAdminInfoEmails", true);
        Flags(r, "ReceivesInfoEmails", "ForecastEnabled", "UserPermissionsMarketingUser");
    }
}
