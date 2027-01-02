using System.Text.RegularExpressions;

namespace Apex.System;

// Field lists of parent rows, of rows read with FIELDS() or aliased calls, and of records built from JSON.
internal sealed partial class Wide19MOrder
{
    private static readonly Regex Aliased = new(@"^(?:toLabel|format)\s*\(\s*([A-Za-z_][\w.]*)\s*\)\s*([A-Za-z_]\w*)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Word = new(@"[A-Za-z_]\w*", RegexOptions.Compiled);
    private static readonly string[] AddressParts = { "Street", "City", "State", "PostalCode", "Country", "StateCode", "CountryCode", "Latitude", "Longitude", "GeocodeAccuracy" };

    private bool InHashOrder, HideNulls;
    private int Extra;
    private HashSet<string> Implied, Sources, Parts;
    private string[] Addresses;
    private Dictionary<string, Wide19MOrder> Parents;
    private Dictionary<string, List<string>> ParentPaths;

    internal static Wide19MOrder FromJson(int extra) => new() { Chosen = new(ProjectNamespace.Comparer), Names = Array.Empty<string>(), InHashOrder = true, Extra = extra };
    internal bool HashOrdered => InHashOrder;

    internal bool ListsAddress(string name) => Addresses != null && name != null && Addresses.Contains(name, ProjectNamespace.Comparer);

    private void NoteParent(string rel, string rest) =>
        ((ParentPaths ??= new(ProjectNamespace.Comparer)).TryGetValue(rel, out var list) ? list : ParentPaths[rel] = new()).Add(rest);

    private void NoteImplied(string key) => (Implied ??= new(ProjectNamespace.Comparer)).Add(key);

    // Completes an order once its select list has been read.
    private void Finish(string target, Map<string, SObjectField> schema, List<string> names)
    {
        Target = target;
        HideFormulas = true;
        if (ParentPaths != null)
        {
            foreach (var rel in ParentPaths.Keys) NoteImplied(rel);
            foreach (var (rel, paths) in ParentPaths)
                if (Parent(target, rel, paths) is { } p) (Parents ??= new(ProjectNamespace.Comparer))[rel] = p;
            ParentPaths = null;
        }
        foreach (var n in names)
        {
            if (!n.EndsWith("Address", StringComparison.OrdinalIgnoreCase) || schema.get(n)?.getDescribe().getType() != DisplayType.ADDRESS) continue;
            Addresses = (Addresses ?? Array.Empty<string>()).Append(n).ToArray();
            foreach (var part in AddressParts) (Parts ??= new(ProjectNamespace.Comparer)).Add(n[..^7] + part);
        }
    }

    // Parent rows lead with Id, follow the select list and leave out null fields.
    private static Wide19MOrder Parent(string owner, string rel, List<string> paths, string known = null)
    {
        var refs = known == null ? SoqlCompat.Relationship(owner, rel)?.getReferenceTo() : null;
        if (known == null && refs is not { Count: 1 }) return null;
        var target = known ?? refs[0].ToString();
        var schema = SoqlCompat.FieldsOf(target);
        if (schema == null) return null;
        var order = new Wide19MOrder { Chosen = new(ProjectNamespace.Comparer) { "Id" }, HideNulls = true };
        var names = new List<string> { "Id" };
        foreach (var path in paths)
        {
            var dot = path.IndexOf('.');
            string name;
            if (dot < 0) name = schema.get(path)?.getDescribe().getName();
            else
            {
                name = SoqlCompat.Relationship(target, path[..dot])?.getName();
                if (name == null && SoqlCompat.Same(path[..dot], "UserRecordAccess")) continue;
                order.NoteParent(path[..dot], path[(dot + 1)..]);
            }
            if (name == null) return null;
            if (order.Chosen.Add(name)) names.Add(name);
        }
        order.Names = names.ToArray();
        order.Finish(target, schema, names);
        return order;
    }

    internal Wide19MOrder ParentOrder(string rel) => Parents != null && Parents.TryGetValue(rel, out var p) ? p : null;
    internal bool HasParents => Parents != null;

    // Shapes this reader does not follow still leave out formulas the query never names.
    internal static Wide19MOrder Loose(string soql, string target)
    {
        var shape = SoqlCompat.Parse(soql);
        if (shape == null || shape.Has("GROUP BY") || SoqlCompat.FieldsOf(target) == null || DataCompatRuntime.IsAggregate(soql)) return null;
        var chosen = new HashSet<string>(ProjectNamespace.Comparer) { "Id" };
        foreach (Match m in Word.Matches(shape.Select)) chosen.Add(m.Value);
        return new Wide19MOrder { Chosen = chosen, Names = W24BLooseNames(shape, target, chosen), Target = target, HideFormulas = true,
            HideAccount = (SoqlCompat.Same(target, "Task") || SoqlCompat.Same(target, "Event")) && !chosen.Contains("AccountId") };
    }

    private bool Unlisted(string name, object value)
    {
        if (value != null) return Sources?.Contains(name) == true;
        return HideNulls && !ListsAddress(name) || Implied?.Contains(name) == true || Parts?.Contains(name) == true;
    }

    private Map<string, object> ArrangeListed(Map<string, object> map)
    {
        var shown = new Map<string, object>();
        shown.EnsureCapacity(map.Count + (Addresses?.Length ?? 0));
        foreach (var n in Names)
        {
            if (map.TryGetValue(n, out var v)) { if (!Unlisted(n, v)) shown.put(n, v is Map<string, object> place && ListsAddress(n) ? Address.FromJson(place) : v); }
            else if (ListsAddress(n)) shown.put(n, null);
        }
        foreach (var pair in map)
            if (!Chosen.Contains(pair.Key) && !Hidden(pair.Key) && !Unlisted(pair.Key, pair.Value)) shown.put(pair.Key, pair.Value);
        return shown;
    }

    // Records read from JSON list their fields in the bucket order of a Java HashMap.
    internal IEnumerable<T> HashOrder<T>(ICollection<T> items, Func<T, string> key)
    {
        var cap = 16;
        while (items.Count + Extra > cap * 3 / 4) cap *= 2;
        return items.OrderBy(i =>
        {
            var h = 0;
            foreach (var c in key(i)) h = unchecked(31 * h + c);
            return (h ^ (int)((uint)h >> 16)) & (cap - 1);
        });
    }

    internal Map<string, object> HashArranged(Map<string, object> map)
    {
        if (map.Count < 2) return map;
        var shown = new Map<string, object>();
        shown.EnsureCapacity(map.Count);
        foreach (var pair in HashOrder(map, p => p.Key)) shown.put(pair.Key, pair.Value);
        return shown;
    }
}

public partial class SObject
{
    private void AdoptParents(Wide19MOrder order)
    {
        clearedParents = null;
        if (!order.HasParents) return;
        foreach (var (name, parent) in parents)
            if (parent != null && order.ParentOrder(name) is { } p) parent.Adopt(p);
    }

    internal void NoteJsonOrder(bool attributes)
    {
        FieldOrder = Wide19MOrder.FromJson(attributes ? 1 : 0);
        if (ApiName == null || !SchemaCatalog.Contains(ApiName)) return;
        string Canonical(string key) => FormulaRuntime.FlowField(ApiName, key)?.getName() is { } n && string.Equals(n, key, StringComparison.OrdinalIgnoreCase) ? n : key;
        if (fields.Keys.All(k => Canonical(k) == k)) return;
        var renamed = new Dictionary<string, object>(fields.Count, ProjectNamespace.Comparer);
        foreach (var pair in fields) renamed[Canonical(pair.Key)] = pair.Value;
        fields.Clear();
        foreach (var pair in renamed) fields[pair.Key] = pair.Value;
    }

    private Map<string, object> Listed(Map<string, object> map) => FieldOrder is { HashOrdered: true } ? FieldOrder.HashArranged(map) : map;

    // Apex leaves empty subquery results and absent parents out of JSON.
    internal bool OmitsInJson(string name, object value)
    {
        if (FieldOrder == null || FieldOrder.HashOrdered) return false;
        if (value == null) return !fields.ContainsKey(name) && clearedParents?.Contains(name) != true;
        return value is List<SObject> { Count: 0 };
    }

    internal Dictionary<string, object> JsonListed(Dictionary<string, object> dict)
    {
        if (FieldOrder is not { HashOrdered: true } || dict.Count < 3) return dict;
        var shown = new Dictionary<string, object>(dict.Count);
        if (dict.TryGetValue("attributes", out var a)) shown["attributes"] = a;
        foreach (var pair in FieldOrder.HashOrder(dict.Where(p => p.Key != "attributes").ToList(), p => p.Key)) shown[pair.Key] = pair.Value;
        return shown;
    }
}
