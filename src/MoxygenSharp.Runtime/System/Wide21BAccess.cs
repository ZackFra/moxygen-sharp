using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class CorpusApiRuntime
{
    // The current user's access to one record.
    internal static SObject AccessOf(ID id)
    {
        var user = UserInfo.getUserId();
        Prepare($"SELECT RecordId FROM UserRecordAccess WHERE UserId = '{user}' AND RecordId = '{id}'", null);
        return Access.TryGetValue(user.to15() + id.to15(), out var row) ? Stored(row) : null;
    }
}

// `SELECT UserRecordAccess.HasReadAccess FROM Account` reads the current user's access to each row.
internal static class Wide21BAccess
{
    private static readonly Regex Column = new(@"^(?<pre>(?:[A-Za-z_]\w*\.)*)UserRecordAccess\.(?<f>\w+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Filter = new(@"(?<![\w:])UserRecordAccess\.\w+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly string[] Columns = "Id RecordId HasReadAccess HasEditAccess HasDeleteAccess HasTransferAccess HasAllAccess MaxAccessLevel".Split(' ');

    private sealed class Plan
    {
        public readonly List<(string[] Path, string Field)> Wanted = new();
        public readonly Dictionary<string, Plan> Children = new(StringComparer.OrdinalIgnoreCase);
    }

    internal static Func<string, Map<string, object>, List<SObject>> Wrap(Func<string, Map<string, object>, List<SObject>> run) => (q, b) => Query(run, q, b);

    private static List<SObject> Query(Func<string, Map<string, object>, List<SObject>> run, string soql, Map<string, object> binds)
    {
        if (soql == null || soql.IndexOf("UserRecordAccess.", StringComparison.OrdinalIgnoreCase) < 0) return run(soql, binds);
        var shape = SoqlCompat.Parse(soql);
        if (shape == null || shape.Alias != null || shape.Has("GROUP BY") || SoqlCompat.FieldsOf(shape.From) == null || DataCompatRuntime.IsAggregate(soql)) return run(soql, binds);
        if (shape.Get("WHERE") is { } where && Filter.IsMatch(DataCompatRuntime.Mask(where))) throw new QueryException("You cannot filter on UserRecordAccess when used in a relationship");
        if (shape.Get("ORDER BY") is { } order && Filter.IsMatch(order)) throw new QueryException("You cannot order by UserRecordAccess when used in a relationship");
        var plan = new Plan();
        var rewritten = Rewrite(shape, plan);
        if (rewritten == null) return run(soql, binds);
        var rows = run(rewritten, binds);
        if (rows != null) foreach (var row in rows) Fill(row, plan);
        return rows;
    }

    private static string Rewrite(SoqlCompat.Shape shape, Plan plan)
    {
        var kept = new List<string>();
        var changed = false;
        foreach (var item in SoqlCompat.Split(shape.Select))
        {
            if (item.StartsWith('(') && item.EndsWith(')') && SoqlCompat.Parse(item[1..^1]) is { } sub)
            {
                var inner = new Plan();
                if (Rewrite(sub, inner) is { } text) { plan.Children[sub.From] = inner; kept.Add("(" + text + ")"); changed = true; }
                else kept.Add(item);
                continue;
            }
            var m = Column.Match(item);
            var field = m.Success ? Columns.FirstOrDefault(c => SoqlCompat.Same(c, m.Groups["f"].Value)) : null;
            if (field == null) { kept.Add(item); continue; }
            if (field is "Id" or "RecordId") throw new QueryException("Can select only a Has*Access field, and MaxAccessLevel");
            changed = true;
            var pre = m.Groups["pre"].Value;
            plan.Wanted.Add((pre.Split('.', StringSplitOptions.RemoveEmptyEntries), field));
            if (pre.Length > 0 && !kept.Contains(pre + "Id", StringComparer.OrdinalIgnoreCase)) kept.Add(pre + "Id");
        }
        if (!changed) return null;
        if (!kept.Any(k => !k.StartsWith('('))) kept.Insert(0, "Id");
        return "SELECT " + string.Join(", ", kept) + " FROM " + shape.From + shape.Text.Substring(shape.FromEnd);
    }

    private static void Fill(SObject row, Plan plan)
    {
        if (row?.Id == null) return;
        foreach (var group in plan.Wanted.GroupBy(w => string.Join(".", w.Path), StringComparer.OrdinalIgnoreCase))
        {
            var at = row;
            foreach (var step in group.First().Path) at = at?.HeldParent(step);
            if (at?.Id == null || CorpusApiRuntime.AccessOf(at.Id) is not { } access) continue;
            var shown = new Apex.SObjects.UserRecordAccess();
            foreach (var (_, field) in group)
                shown.PutInternal(field, access.GetStoredField(field));
            at.AdoptParent("UserRecordAccess", shown);
        }
        if (plan.Children.Count == 0) return;
        foreach (var (name, list) in row.GetChildren())
            if (list != null && plan.Children.TryGetValue(name, out var inner))
                foreach (var child in list) Fill(child, inner);
    }
}
