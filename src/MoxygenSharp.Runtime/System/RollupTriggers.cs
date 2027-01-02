using System.Globalization;
using System.Runtime.CompilerServices;

namespace Apex.System;

// Salesforce recalculates roll-up summaries after the child's after triggers and
// runs the parent's update triggers when a summary value changes.
public static partial class TriggerDispatcher
{
    private sealed class RollupChange
    {
        public string Parent;
        public ID Id;
        public Dictionary<string, object> Before = new(StringComparer.OrdinalIgnoreCase);
        public List<Row> Children = new();
    }

    [ThreadStatic]
    private static Dictionary<ID, RollupChange> pendingRollups;

    private static bool HasRollupTriggers(List<SObject> records)
    {
        if (records == null || !RollupRuntime.Any) return false;
        string last = null;
        foreach (var record in records)
        {
            var name = record?.ApiName;
            if (name == null || name == last) continue;
            last = name;
            foreach (var summary in RollupRuntime.SummariesOf(name))
            {
                if (HasRelevant(new List<SObject> { new SObject(summary.Parent) }, "update")) return true;
            }
        }

        return false;
    }

    private static List<RollupChange> RecalculateRollups(Row[] rows)
    {
        var changes = new Dictionary<ID, RollupChange>();
        if (!RollupRuntime.Any) return new();
        foreach (var group in rows.GroupBy(r => r.Record.ApiName ?? "", StringComparer.OrdinalIgnoreCase))
        {
            var summaries = RollupRuntime.SummariesOf(group.Key);
            if (summaries.Length == 0) continue;
            var children = group.Select(r =>
            {
                var id = r.Record.Id ?? r.Result.getId();
                var created = r.Operation is "insert" or "undelete" || r.Result is Database.UpsertResult { created: true };
                var before = created ? null : r.Old;
                var after = r.Operation == "delete" ? null : Find(id);
                return (Row: r, Id: id, Before: before, After: after);
            }).Where(c => c.Id != null).ToArray();
            var replaced = children.Select(c => c.Id).ToHashSet();
            var prior = children.Where(c => c.Before != null).Select(c => c.Before).ToArray();

            foreach (var summary in summaries)
            {
                var touched = new Dictionary<ID, List<Row>>();
                foreach (var child in children)
                {
                    foreach (var version in new[] { child.Before, child.After })
                    {
                        var parentId = RollupRuntime.ParentId(version, summary.ForeignKey);
                        if (parentId == null) continue;
                        if (!touched.TryGetValue(parentId, out var list)) touched[parentId] = list = new();
                        if (!list.Contains(child.Row)) list.add(child.Row);
                    }
                }

                foreach (var (parentId, list) in touched)
                {
                    var parent = Find(parentId);
                    if (parent == null) continue;
                    var field = summary.Field.getName();
                    var before = RollupRuntime.ReadBefore(parent, summary.Field, replaced, prior);
                    if (RollupRuntime.Same(before, RollupRuntime.Read(parent, field))) continue;
                    if (!changes.TryGetValue(parentId, out var change)) changes[parentId] = change = new RollupChange { Parent = summary.Parent, Id = parentId };
                    change.Before[field] = before;
                    foreach (var row in list) if (!change.Children.Contains(row)) change.Children.add(row);
                }
            }
        }

        return new List<RollupChange>(changes.Values);
    }

    private static void FireRollupUpdates(List<RollupChange> changes, bool allOrNone)
    {
        if (changes.Count == 0) return;
        foreach (var group in changes.GroupBy(c => c.Parent, StringComparer.OrdinalIgnoreCase))
        {
            var parents = new List<SObject>();
            foreach (var change in group)
            {
                var parent = SchemaCatalog.NewSObject(change.Parent);
                parent.Id = change.Id;
                parents.add(parent);
            }

            if (!HasRelevant(parents, "update")) continue;
            var outer = pendingRollups;
            pendingRollups = group.ToDictionary(c => c.Id);
            try
            {
                var results = Database.UpdateWithoutLimits(parents, false);
                var index = 0;
                foreach (var change in group)
                {
                    var result = results[index++];
                    if (result.isSuccess()) continue;
                    foreach (var child in change.Children) child.Record.AddTriggerErrors(result.getErrors());
                }
                if (allOrNone) ReportOnChildren(group);
            }
            finally
            {
                pendingRollups = outer;
            }
        }
    }

    private static void ApplyRollupPrior(Row row)
    {
        if (pendingRollups == null || row.Old == null || row.Record?.Id == null || row.Operation != "update") return;
        if (pendingRollups.Remove(row.Record.Id, out var change)) RollupRuntime.Pin(row.Old, change.Before);
    }
}

public partial class SObject
{
    internal void AddTriggerErrors(IEnumerable<Database.Error> errors) => (triggerErrors ??= new()).AddRange(errors);
}

internal static partial class RollupRuntime
{
    internal sealed record Summary(string Parent, string ForeignKey, DescribeFieldResult Field);

    private static Dictionary<string, Summary[]> byChild = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConditionalWeakTable<SObject, Dictionary<string, object>> Pinned = new();

    [ThreadStatic]
    private static (HashSet<ID> Replaced, SObject[] Prior) rewind;

    internal static bool Any => byChild.Count > 0;

    internal static void Index(string parent, IEnumerable<FieldDef> fields)
    {
        var found = fields.Where(f => !string.IsNullOrWhiteSpace(f.SummaryOperation)).ToArray();
        if (found.Length == 0 && byChild.Count == 0) return;
        var all = byChild.SelectMany(p => p.Value.Select(s => (Child: p.Key, Summary: s)))
            .Where(p => !string.Equals(p.Summary.Parent, parent, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var field in found)
        {
            if (!TrySplit(field.SummaryForeignKey, out var child, out var key)) continue;
            var describe = Describe(parent, field.Name);
            if (describe != null) all.Add((child, new Summary(parent, key, describe)));
        }

        byChild = all.GroupBy(p => p.Child, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Summary).ToArray(), StringComparer.OrdinalIgnoreCase);
    }

    internal static Summary[] SummariesOf(string child) =>
        child != null && byChild.TryGetValue(child, out var list) ? list : Array.Empty<Summary>();

    internal static ID ParentId(SObject child, string key)
    {
        var raw = child?.GetStoredField(key);
        if (raw is ID id) return id;
        var text = Convert.ToString(raw, CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return ID.valueOf(text); }
        catch (global::System.Exception) { return null; }
    }

    internal static void Pin(SObject record, Dictionary<string, object> values) => Pinned.AddOrUpdate(record, values);

    internal static object ReadBefore(SObject parent, DescribeFieldResult field, HashSet<ID> replaced, SObject[] prior)
    {
        rewind = (replaced, prior);
        try { return Aggregate(parent, field); }
        catch (Exception) { return Read(parent, field.getName()); }
        finally { rewind = default; }
    }

    internal static bool Same(object left, object right)
    {
        if (IsBlank(left) || IsBlank(right)) return IsBlank(left) && IsBlank(right);
        return Compare(left, right) == 0;
    }
}
