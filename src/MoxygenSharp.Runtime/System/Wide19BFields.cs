using System.Text.RegularExpressions;

namespace Apex.System;

internal static partial class OrgACompat
{
    private static readonly Lazy<Dictionary<string, Dictionary<string, int>>> Ranks = new(() =>
    {
        var all = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in Data.Value.Fields.Keys)
        {
            var dot = key.IndexOf('.');
            var owner = key[..dot];
            if (!all.TryGetValue(owner, out var ranks)) all[owner] = ranks = new(StringComparer.OrdinalIgnoreCase);
            ranks[key[(dot + 1)..]] = ranks.Count;
        }
        return all;
    });

    // Position of each field in the org's describe order.
    internal static Dictionary<string, int> DescribeOrder(string o) => o == null ? null : Ranks.Value.GetValueOrDefault(o);
}

public static partial class SoqlCompat
{
    private static readonly Regex PlainItem = new(@"^(?:(?:toLabel|format|convertCurrency)\s*\(\s*)?([A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s*(?:\)\s*([A-Za-z_]\w*)?)?$", I);
    private static readonly Dictionary<string, int> CustomOrder = "Id OwnerId IsDeleted Name CurrencyIsoCode RecordTypeId CreatedDate CreatedById LastModifiedDate LastModifiedById SystemModstamp LastActivityDate LastViewedDate LastReferencedDate"
        .Split(' ').Select((n, i) => (n, i)).ToDictionary(p => p.n, p => p.i, StringComparer.OrdinalIgnoreCase);

    // The standard fields FIELDS(STANDARD) stands for, in describe order.
    internal static List<string> StandardFields(string target)
    {
        var ranks = target.EndsWith("__c", StringComparison.OrdinalIgnoreCase) ? CustomOrder : OrgACompat.DescribeOrder(target);
        var names = FieldsOf(target).Values.Select(t => t.getDescribe()).Where(f => !f.isCustom()).Select(f => f.getName()).Distinct(StringComparer.OrdinalIgnoreCase).Where(n => !Ownerless(target, n));
        return new List<string>(ranks == null ? names : names.OrderBy(n => ranks.TryGetValue(n, out var r) ? r : Rank(ranks, n)));
    }

    private static List<string> ExpandFields(Shape shape, string target, List<string> items)
    {
        var calls = items.Select(i => FieldsCall.Match(i)).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
        if (calls.Count == 0) return null;
        foreach (var c in calls)
            if (c.ToUpperInvariant() is not ("ALL" or "CUSTOM" or "STANDARD"))
                throw new QueryException($"The SOQL FIELDS function only supports arguments of (all), (custom), (standard); ({c}) is not supported.");
        if (calls.Count > 1 && Same(calls[1], "STANDARD")) throw new QueryException($"Invalid field: '{calls[0]}'");
        // Apex supports only FIELDS(STANDARD); the other forms are for API queries.
        if (calls.Any(c => !Same(c, "STANDARD"))) throw new QueryException("The SOQL FIELDS function is not supported with an unbounded set of fields in this API.");

        var standard = StandardFields(target);
        var all = new HashSet<string>(standard, StringComparer.OrdinalIgnoreCase);
        var output = new List<string>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (FieldsCall.IsMatch(item)) continue;
            output.Add(item);
            var m = PlainItem.Match(item);
            if (!m.Success || m.Groups[2].Success) continue;
            var path = m.Groups[1].Value;
            var dot = path.IndexOf('.');
            if (dot > 0 && (Same(path[..dot], shape.From) || Same(path[..dot], shape.Alias))) { path = path[(dot + 1)..]; dot = path.IndexOf('.'); }
            if (dot > 0)
            {
                if (Relationship(target, path[..dot])?.getName() is { } key) taken.Add(key);
                continue;
            }
            if (all.Contains(path)) throw new QueryException("duplicate field selected: " + (Field(target, path)?.getName() ?? path));
            taken.Add(path);
        }
        output.AddRange(standard.Where(taken.Add));
        if (output.Count == 0) output.Add("Id");
        return output;
    }

    // The query with FIELDS() spelled out, for readers of its select list.
    internal static string ExpandedFields(string soql, string target)
    {
        if (soql == null || soql.IndexOf("fields", StringComparison.OrdinalIgnoreCase) < 0) return soql;
        var shape = Parse(soql);
        if (shape == null || !AnyFields.IsMatch(Flat(shape.Select))) return soql;
        target ??= shape.From;
        if (FieldsOf(target) == null) return soql;
        try
        {
            var items = ExpandFields(shape, target, Split(shape.Select));
            return items == null ? soql : "SELECT " + string.Join(", ", items) + " FROM " + shape.From + soql.Substring(shape.FromEnd);
        }
        catch (QueryException) { return soql; }
    }
}
