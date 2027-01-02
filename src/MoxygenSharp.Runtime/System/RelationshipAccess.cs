using System.Globalization;

namespace Apex.System;

public partial class SObject
{
    private HashSet<string> assignedParents;

    // Assignment to a relationship field, as in `child.Parent__r = new Parent__c(Ext__c = 'x')`.
    public void AssignParent(string relationship, SObject parent)
    {
        CheckWritable();
        parents[relationship] = parent;
        (assignedParents ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(relationship);
    }

    internal bool HasAssignedParents => assignedParents is { Count: > 0 };

    internal void ResolveAssignedParents()
    {
        if (assignedParents == null) return;
        foreach (var relationship in assignedParents.ToArray())
        {
            var field = SoqlCompat.Relationship(ApiName, relationship);
            if (field == null || !parents.TryGetValue(relationship, out var parent)) continue;
            if (parent == null)
            {
                put(field.getName(), null);
            }
            else if (parent.Id != null)
            {
                if (ApiName == "Asset" && Id == null) { assignedParents.Remove(relationship); continue; }
                if (get(field.getName()) == null) put(field.getName(), parent.Id);
            }
            else
            {
                var target = field.getReferenceTo().Count == 1 ? field.getReferenceTo()[0].ToString() : parent.ApiName;
                var keys = parent.getPopulatedFieldsAsMap().Where(p => p.Value != null && SoqlCompat.Field(target, p.Key) is { } f && !f.isCalculated()).ToList();
                var external = keys.Where(p => SoqlCompat.Field(target, p.Key).isExternalID()).ToList();
                if (external.Count > 0) keys = external.Take(1).ToList();
                if (keys.Count == 0) continue;
                var binds = new Map<string, object>();
                var conditions = new List<string>();
                foreach (var key in keys)
                {
                    var name = "k" + conditions.Count;
                    binds[name] = key.Value;
                    conditions.Add(key.Key + " = :" + name);
                }
                var found = LocalDatabase.QueryHandler?.Invoke($"SELECT Id FROM {target} WHERE {string.Join(" AND ", conditions)} LIMIT 2", binds);
                var shown = Convert.ToString(keys[0].Value, CultureInfo.InvariantCulture);
                if (found == null || found.Count == 0) throw new DmlException($"INVALID_FIELD, Foreign key external ID: {shown} not found for field {keys[0].Key} in entity {target}");
                if (found.Count > 1) throw new DmlException($"INVALID_FIELD, Foreign key external ID: {shown} found more than once for field {keys[0].Key} in entity {target}");
                put(field.getName(), found[0].Id);
                parents.Remove(relationship);
            }
            assignedParents.Remove(relationship);
        }
    }
}

// Typed relationship access used by transpiled Apex.
public static partial class RelationshipAccess
{
    internal static void Resolve(IEnumerable<SObject> records)
    {
        if (records == null) return;
        foreach (var record in records) record?.ResolveAssignedParents();
    }

    // A heterogeneous insert runs one chunk per type, so children can refer
    // by external id to parents inserted earlier in the same list.
    internal static List<Database.SaveResult> InsertInChunks(List<SObject> records, bool allOrNone)
    {
        if (records == null || records.Count < 2 || !records.Any(r => r != null && r.HasAssignedParents)) return null;
        var first = records[0]?.ApiName;
        if (records.Any(r => r == null) || records.All(r => SoqlCompat.Same(r.ApiName, first))) return null;
        var results = new List<Database.SaveResult>();
        var savepoint = allOrNone ? EventBusRuntime.Savepoint() : null;
        try
        {
            for (var start = 0; start < records.Count;)
            {
                var chunk = new List<SObject>();
                var type = records[start].ApiName;
                while (start < records.Count && SoqlCompat.Same(records[start].ApiName, type)) chunk.Add(records[start++]);
                results.AddRange(WithParents(chunk, allOrNone, "insert", ok =>
                {
                    ActivityAccountRuntime.Prepare(ok);
                    return Database.InsertChunk(ok, allOrNone);
                }));
            }
        }
        catch when (savepoint != null) { EventBusRuntime.Rollback(savepoint); throw; }
        return results;
    }

    public static SObject Assign(SObject record, string relationship, SObject parent)
    {
        record.AssignParent(relationship, parent);
        return parent;
    }

    public static T MxParent<T>(this SObject record, string relationship) where T : SObject => Parent<T>(record, relationship);
    public static List<T> MxChildren<T>(this SObject record, string relationship) where T : SObject => Children<T>(record, relationship);

    public static T Parent<T>(SObject record, string relationship) where T : SObject
    {
        var parent = record.getSObject(relationship);
        if (parent == null && typeof(T) == typeof(Apex.SObjects.User) && record.get(relationship + "Id") != null)
        {
            LocalDatabase.AllHandler?.Invoke("User");
            parent = record.getSObject(relationship);
        }
        return As<T>(parent);
    }

    public static T As<T>(SObject record) where T : SObject
    {
        if (record == null || record is T) return (T)record;
        if (Activator.CreateInstance(typeof(T)) is not T typed) return null;
        foreach (var pair in record.getPopulatedFieldsAsMap()) typed.put(pair.Key, pair.Value);
        typed.LiveFormulas = record.LiveFormulas;
        typed.CopyRelated(record);
        foreach (var pair in record.GetParents()) typed.putSObject(pair.Key, pair.Value);
        foreach (var pair in record.GetChildren()) typed.putSObjects(pair.Key, pair.Value);
        return typed;
    }

    public static List<T> Children<T>(SObject record, string relationship) where T : SObject
    {
        var records = record.getSObjects(relationship);
        return records == null ? new List<T>() : new List<T>(records.Select(As<T>));
    }
}
