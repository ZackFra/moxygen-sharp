namespace Apex.System;

// DML rules for custom relationship fields: master-detail is required,
// Restrict lookups block deletion and other lookups are cleared.
internal static class RelationshipDml
{
    private sealed class Rules
    {
        public DescribeSObjectResult Describe;
        public string[] Masters;
        public string[] Cascades;
        public string[] Restricts;
        public string[] Clears;
    }

    private readonly record struct Cleared(ID Child, string Field, ID Parent);

    private static readonly Dictionary<string, Rules> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static Dictionary<ID, Cleared[]> cleared = new();

    internal static void Reset() => cleared = new();
    internal static object Snapshot() => new Dictionary<ID, Cleared[]>(cleared);
    internal static void Restore(object snapshot)
    {
        if (snapshot is Dictionary<ID, Cleared[]> saved) cleared = new(saved);
    }

    private static Rules For(string name)
    {
        if (name == null) return null;
        var custom = name.EndsWith("__c", StringComparison.OrdinalIgnoreCase);
        var standard = Wide8ACompat.ClearedLookups(name);
        if (!custom && standard.Length == 0 && !SchemaCatalog.HasStandardCustomFields(name)) return null;
        if (!SchemaCatalog.Contains(name)) return null;
        var describe = SchemaCatalog.GetType(name).getDescribe();
        if (Cache.TryGetValue(name, out var rules) && ReferenceEquals(rules.Describe, describe)) return rules;

        var fields = describe.fields.getMap().Values.Select(t => t.getDescribe())
            .Where(f => f.getType() == DisplayType.REFERENCE && f.isCustom()).ToArray();
        var lookups = fields.Where(f => !f.isCascadeDelete()).ToArray();
        rules = new Rules
        {
            Describe = describe,
            Masters = fields.Where(f => f.isMasterDetail()).Select(f => f.getName()).ToArray(),
            Cascades = fields.Where(f => f.isCascadeDelete()).Select(f => f.getName()).ToArray(),
            Restricts = lookups.Where(f => f.isRestrictedDelete()).Select(f => f.getName()).ToArray(),
            Clears = lookups.Where(f => !f.isRestrictedDelete() && f.isNillable()).Select(f => f.getName()).Concat(standard).ToArray()
        };
        Cache[name] = rules;
        return rules;
    }

    internal static bool HasMasters(SObject record) => For(record?.ApiName)?.Masters.Length > 0;

    internal static Database.Error CheckMasters(SObject record, bool inserting)
    {
        var masters = For(record?.ApiName)?.Masters;
        if (masters == null || masters.Length == 0) return null;
        if (inserting ? record.Id != null : TriggerDispatcher.Find(record.Id) == null) return null;
        var missing = masters.Where(m => (inserting || record.isSet(m)) && string.IsNullOrWhiteSpace(Convert.ToString(record.GetStoredField(m)))).ToArray();
        if (missing.Length == 0) return null;
        var error = new Database.Error { statusCode = StatusCode.REQUIRED_FIELD_MISSING, message = "Required fields are missing: [" + string.Join(", ", missing) + "]" };
        foreach (var name in missing) error.AddField(name);
        return error;
    }

    private sealed class Index
    {
        public readonly Dictionary<ID, global::System.Collections.Generic.List<(SObject Row, string Field)>> Cascade = new();
        public readonly Dictionary<ID, global::System.Collections.Generic.List<(SObject Row, string Field)>> Restrict = new();
        public readonly Dictionary<ID, global::System.Collections.Generic.List<(SObject Row, string Field)>> Clear = new();
        public bool Any => Restrict.Count > 0 || Clear.Count > 0;

        public Index()
        {
            foreach (var table in DataCompatRuntime.StoreHandler())
            {
                var rules = For(table.Key);
                if (rules == null) continue;
                foreach (var row in table.Value)
                {
                    if (row == null || row.IsDeleted) continue;
                    Add(Cascade, row, rules.Cascades);
                    Add(Restrict, row, rules.Restricts);
                    Add(Clear, row, rules.Clears);
                }
            }
        }

        private static void Add(Dictionary<ID, global::System.Collections.Generic.List<(SObject, string)>> map, SObject row, string[] fields)
        {
            foreach (var field in fields)
            {
                var parent = DataCompatRuntime.AsId(row.GetStoredField(field));
                if (parent == null) continue;
                if (!map.TryGetValue(parent, out var list)) map[parent] = list = new();
                list.Add((row, field));
            }
        }

        public HashSet<ID> Tree(ID root)
        {
            var seen = new HashSet<ID> { root };
            var queue = new Queue<ID>();
            queue.Enqueue(root);
            while (queue.Count > 0)
            {
                if (!Cascade.TryGetValue(queue.Dequeue(), out var children)) continue;
                foreach (var (child, _) in children)
                {
                    if (seen.Add(child.Id)) queue.Enqueue(child.Id);
                }
            }

            return seen;
        }
    }

    internal static List<Database.DeleteResult> Delete(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.DeleteResult>> handler)
    {
        if (records == null || records.Count == 0 || DataCompatRuntime.StoreHandler == null) return handler(records, allOrNone);
        var index = new Index();
        if (!index.Any) return handler(records, allOrNone);

        var failures = new Database.Error[records.Count];
        if (index.Restrict.Count > 0)
        {
            for (var i = 0; i < records.Count; i++)
            {
                var id = records[i]?.Id;
                var stored = TriggerDispatcher.Find(id);
                if (stored == null || stored.IsDeleted) continue;
                var tree = index.Tree(id);
                foreach (var member in tree)
                {
                    if (!index.Restrict.TryGetValue(member, out var blockers)) continue;
                    var blocker = blockers.Select(b => b.Row).FirstOrDefault(r => !tree.Contains(r.Id));
                    if (blocker == null) continue;
                    failures[i] = new Database.Error
                    {
                        statusCode = StatusCode.DELETE_FAILED,
                        message = "Your attempt to delete " + (Convert.ToString(stored.GetStoredField("Name")) ?? id.ToString()) +
                            " could not be completed because it is associated with the following " + blocker.ApiName + ": " +
                            (Convert.ToString(blocker.GetStoredField("Name")) ?? blocker.Id.ToString())
                    };
                    if (allOrNone) throw TriggerDispatcher.DmlFailure("delete", i, id.ToString(), failures[i]);
                    break;
                }
            }
        }

        var trees = records.Select(r => r?.Id == null ? null : index.Tree(r.Id)).ToArray();
        var ready = new List<SObject>(records.Where((_, i) => failures[i] == null));
        var done = ready.Count == 0 ? new List<Database.DeleteResult>() : handler(ready, allOrNone);
        var results = new List<Database.DeleteResult>();
        var cursor = 0;
        for (var i = 0; i < records.Count; i++)
        {
            if (failures[i] != null)
            {
                results.add(new Database.DeleteResult { success = false, id = records[i].Id.ToString(), errors = new List<Database.Error> { failures[i] } });
                continue;
            }

            var result = done[cursor++];
            results.add(result);
            if (result == null || !result.isSuccess() || trees[i] == null) continue;
            var changes = new global::System.Collections.Generic.List<Cleared>();
            foreach (var member in trees[i])
            {
                if (!index.Clear.TryGetValue(member, out var children)) continue;
                foreach (var (child, field) in children)
                {
                    var current = TriggerDispatcher.Find(child.Id);
                    if (current == null || current.IsDeleted) continue;
                    current.PutInternal(field, null);
                    if (field == "ParentId" && current.ApiName == "Asset") continue;
                    changes.Add(new Cleared(child.Id, field, member));
                }
            }

            if (changes.Count > 0) cleared[records[i].Id] = changes.ToArray();
            else cleared.Remove(records[i].Id);
        }

        return results;
    }

    // Undeleting the parent restores lookups that are still empty.
    internal static List<Database.UndeleteResult> Undelete(List<Database.UndeleteResult> results)
    {
        if (results == null || cleared.Count == 0) return results;
        foreach (var result in results)
        {
            if (result == null || !result.isSuccess() || result.getId() == null) continue;
            if (!cleared.Remove(result.getId(), out var changes)) continue;
            foreach (var change in changes)
            {
                var child = TriggerDispatcher.Find(change.Child);
                if (child != null && child.GetStoredField(change.Field) == null) child.PutInternal(change.Field, change.Parent);
            }
        }

        return results;
    }
}
