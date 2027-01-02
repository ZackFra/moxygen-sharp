using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class SoqlAggregate
{
    // ROLLUP over several keys nests each subtotal after its group; otherwise the grand total leads.
    private static List<Group> Arrange(Plan plan, List<Group> groups)
    {
        if (plan.Mode == null || plan.Keys.Count == 0) return groups;
        var n = plan.Keys.Count;
        if (groups.Count == 0)
        {
            groups.Add(new Group { Keys = new object[n], Rolled = Enumerable.Repeat(true, n).ToArray() });
            return groups;
        }
        if (plan.Mode == "CUBE" || n == 1)
        {
            var total = groups[^1];
            groups.RemoveAt(groups.Count - 1);
            groups.Insert(0, total);
            return groups;
        }
        var ranks = plan.Keys.Select(k => k.Fn == null ? Wide11BSoql.Ranks(k.Field) : null).ToArray();
        var nullsFirst = plan.Keys.Select(k => k.Fn == null && k.Field?.getType() == DisplayType.PICKLIST).ToArray();
        var comparer = Comparer<Group>.Create((a, b) =>
        {
            for (var i = 0; i < n; i++)
            {
                if (a.Rolled[i] || b.Rolled[i]) return a.Rolled[i].CompareTo(b.Rolled[i]);
                object x = a.Keys[i], y = b.Keys[i];
                if (x == null && y == null) continue;
                if (x == null) return nullsFirst[i] ? -1 : 1;
                if (y == null) return nullsFirst[i] ? 1 : -1;
                var c = ranks[i] != null && x is string sx && y is string sy ? Wide10BSort.Compare(ranks[i], sx, sy) : SoqlCompat.Compare(x, y);
                if (c != 0) return c;
            }
            return 0;
        });
        return new List<Group>(groups.OrderBy(g => g, comparer));
    }

    private static object GroupKey(SObject row, Expr e)
    {
        var value = Read(row, e);
        if (value == null && e.Fn == null && !e.Path.Contains('.') && e.Field?.getType() == DisplayType.BOOLEAN
            && !e.Field.isCustom() && !e.Field.isCalculated() && e.Name is not ("IsActive" or "IsDeleted")) return false;
        return value;
    }

    private static void CheckSummable(string fn, Expr arg)
    {
        if (arg.Path != null && arg.Field.getType() == DisplayType.STRING && !arg.Field.isCustom())
            throw new QueryException($"field {arg.Path} does not support aggregate operator {fn.ToUpperInvariant()}");
    }
}

public static partial class SoqlCompat
{
    private static readonly Regex DateFnIn = new(@"(?<![\w.])(?<call>(?:CALENDAR_(?:MONTH|YEAR|QUARTER)|DAY_IN_(?:MONTH|WEEK|YEAR)|FISCAL_(?:MONTH|QUARTER|YEAR)|HOUR_IN_DAY|WEEK_IN_(?:MONTH|YEAR))\s*\(\s*[\w.]+\s*\))\s*(?<not>NOT\s+)?IN\s*(?:\(\s*(?<items>-?\d+(?:\s*,\s*-?\d+)*)\s*\)|:\s*(?<bind>\w+))", I);
    private static readonly Regex DateFilter = new(@"(?<![\w.:])(?<f>[A-Za-z_][\w.]*)\s*(?:<=|>=|!=|<>|=|<|>)\s*(?<v>\d{4}-\d{2}-\d{2}(?:T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:?\d{2})?)?)(?![\w])", I);

    internal static string PrepareDateFilters(string soql, Map<string, object> binds)
    {
        if (soql.IndexOf("where", StringComparison.OrdinalIgnoreCase) < 0) return soql;
        if (DateConst.IsMatch(soql)) CheckDateFilters(soql, null, false);
        if (binds == null || soql.IndexOf('_') < 0 || soql.IndexOf('(') < 0) return soql;
        var masked = DataCompatRuntime.Mask(soql);
        if (!DateFnIn.IsMatch(masked)) return soql;
        var edits = new List<(int, int, string)>();
        foreach (Match m in DateFnIn.Matches(masked))
        {
            string[] items;
            if (m.Groups["items"].Success) items = m.Groups["items"].Value.Split(',').Select(s => s.Trim()).ToArray();
            else if (TryBind(binds, m.Groups["bind"].Value, out var bound) && bound is global::System.Collections.IEnumerable list && bound is not string)
            {
                var values = list.Cast<object>().Select(v => ApexBoxing.Unbox(v)).ToArray();
                if (values.Length == 0)
                {
                    edits.Add((m.Index, m.Length, m.Groups["not"].Success ? "Id != null" : "Id = null"));
                    continue;
                }
                if (!values.All(v => v is int or long)) continue;
                items = values.Select(v => Convert.ToString(v, global::System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            }
            else continue;
            var negate = m.Groups["not"].Success;
            var call = m.Groups["call"].Value;
            edits.Add((m.Index, m.Length, "(" + string.Join(negate ? " AND " : " OR ", items.Distinct().Select(v => call + (negate ? " != " : " = ") + v)) + ")"));
        }
        return Apply(soql, edits);
    }

    private static void CheckDateFilters(string soql, string parent, bool child)
    {
        var shape = Parse(soql);
        if (shape == null || shape.Alias != null) return;
        var target = child ? (parent == null ? null : Child(parent, shape.From)?.getChildSObject().ToString()) : shape.From;
        if (target == null || FieldsOf(target) == null) return;
        var masked = DataCompatRuntime.Mask(soql);
        var inner = Subqueries(masked);
        foreach (var (start, end) in inner) CheckDateFilters(soql.Substring(start + 1, end - start - 1), target, end <= shape.FromEnd);
        foreach (Match m in DateFilter.Matches(masked, shape.FromEnd))
        {
            if (inner.Any(s => m.Index > s.Start && m.Index < s.End)) continue;
            var path = m.Groups["f"].Value;
            var field = Describe(target, path, out var polymorphic);
            if (field == null || polymorphic) continue;
            var timed = m.Groups["v"].Length > 10;
            var type = field.getType();
            var expected = type == DisplayType.DATE && timed ? "date" : type == DisplayType.DATETIME && !timed ? "dateTime" : null;
            if (expected != null) throw new QueryException($"value of filter criterion for field '{path}' must be of type {expected} and should not be enclosed in quotes");
        }
    }
}

internal static class Wide11BSoql
{
    private static readonly Regex TypeOf = new(@"\bTYPEOF\s+(?<rel>[\w.]+)(?<body>.*?)\bEND\b", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    internal static Dictionary<string, int> Ranks(DescribeFieldResult f)
    {
        if (f == null || f.getType() != DisplayType.PICKLIST) return null;
        var values = f.getPicklistValues();
        if (values == null || values.size() == 0) return null;
        var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in values) if (v.getValue() is { } text) ranks.TryAdd(text, ranks.Count);
        return ranks;
    }

    // Week 1 of the year is January 1 through 7.
    internal static object DateFunction(string fn, object value)
    {
        var result = SoqlCompat.DateFunction(fn, value);
        if (result != null && SoqlCompat.Same(fn, "week_in_month"))
            return SoqlCompat.DateFunction("day_in_month", value) is { } d && SoqlCompat.IsNumber(d) ? ((int)SoqlCompat.Number(d) - 1) / 7 + 1 : result;
        if (result == null || !SoqlCompat.Same(fn, "week_in_year")) return result;
        return SoqlCompat.DateFunction("day_in_year", value) is { } day && SoqlCompat.IsNumber(day) ? ((int)SoqlCompat.Number(day) - 1) / 7 + 1 : result;
    }

    internal static Func<string, Map<string, object>, List<SObject>> Wrap(Func<string, Map<string, object>, List<SObject>> run) => (q, b) => Query(run, q, b);

    private static List<SObject> Query(Func<string, Map<string, object>, List<SObject>> run, string soql, Map<string, object> binds)
    {
        if (soql == null || soql.IndexOf("typeof", StringComparison.OrdinalIgnoreCase) < 0) return run(soql, binds);
        var shape = SoqlCompat.Parse(soql);
        if (shape == null) return run(soql, binds);
        var clauses = TypeOf.Matches(SoqlCompat.Flat(DataCompatRuntime.Mask(shape.Select))).Cast<Match>().ToArray();
        if (clauses.Length == 0) return run(soql, binds);

        List<SObject> rows;
        if (clauses.Length == 1) rows = run(soql, binds);
        else
        {
            // The engine reads one TYPEOF clause per query.
            var tail = " FROM " + shape.From + soql.Substring(shape.FromEnd);
            var edits = new List<(int, int, string)>();
            foreach (var extra in clauses.Skip(1))
            {
                var after = shape.Select.IndexOf(',', extra.Index + extra.Length);
                if (after >= 0 && shape.Select.Substring(extra.Index + extra.Length, after - extra.Index - extra.Length).Trim().Length == 0)
                    edits.Add((extra.Index, after + 1 - extra.Index, ""));
                else
                {
                    var before = shape.Select.LastIndexOf(',', extra.Index);
                    if (before < 0) return run(soql, binds);
                    edits.Add((before, extra.Index + extra.Length - before, ""));
                }
            }
            var rest = SoqlCompat.Apply(shape.Select, new List<(int, int, string)>(edits.Append((clauses[0].Index, clauses[0].Length, "\u0001"))));
            var plain = SoqlCompat.Split(rest).Where(s => s != "\u0001").Append(shape.Select.Substring(clauses[0].Index, clauses[0].Length));
            rows = run("SELECT " + string.Join(", ", plain) + tail, binds);
            if (rows == null || rows.Count == 0) return rows;
            var byId = new Dictionary<string, SObject>();
            foreach (var r in rows) if (r?.Id != null) byId[r.Id.to15()] = r;
            foreach (var extra in clauses.Skip(1))
            {
                var rel = SoqlCompat.Relationship(shape.From, extra.Groups["rel"].Value);
                foreach (var other in run("SELECT " + shape.Select.Substring(extra.Index, extra.Length) + tail, binds) ?? new List<SObject>())
                {
                    if (other?.Id == null || !byId.TryGetValue(other.Id.to15(), out var row)) continue;
                    foreach (var pair in other.GetParents()) row.AdoptParent(pair.Key, pair.Value);
                    if (rel != null && other.GetStoredField(rel.getName()) is { } id) row.PutInternal(rel.getName(), id);
                }
            }
        }
        if (rows == null) return rows;
        var names = new HashSet<string>(clauses.Select(c => c.Groups["rel"].Value), StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
            if (row != null)
                foreach (var pair in row.GetParents())
                    if (pair.Value != null && names.Contains(pair.Key)) pair.Value.HideNullFields = true;
        return rows;
    }
}

public partial class SObject
{
    // Parents read through TYPEOF list Id first and leave out null fields, which still count as set.
    internal bool HideNullFields;

    internal void AdoptParent(string name, SObject parent) => parents[name] = parent;

    private Map<string, object> WithoutNulls(Map<string, object> map)
    {
        var shown = new Map<string, object>();
        if (map.ContainsKey("Id")) shown.put("Id", map.get("Id"));
        foreach (var pair in map) if (pair.Value != null && !SoqlCompat.Same(pair.Key, "Id")) shown.put(pair.Key, pair.Value);
        return shown;
    }
}
