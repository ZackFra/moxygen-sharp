using System.Globalization;

namespace Apex.System;

// Change Data Capture: DML on an object with a change event trigger queues an
// event on the event bus. Apex tests opt in with Test.enableChangeDataCapture().
public static partial class EventBusRuntime
{
    private const string ChangeSuffix = "ChangeEvent";
    private static bool captureInTest;
    private static string transactionKey;
    private static int changeSequence;
    private static long commitNumber;

    private static readonly HashSet<string> Uncaptured = new(StringComparer.OrdinalIgnoreCase)
        { "Id", "IsDeleted", "SystemModstamp", "LastViewedDate", "LastReferencedDate" };

    internal static void EnableCapture() => captureInTest = true;

    private static void ResetCapture()
    {
        captureInTest = false;
        transactionKey = null;
        changeSequence = 0;
        commitNumber = 0;
    }

    private static string ChangeEventOf(string entity) =>
        entity == null ? null : entity.EndsWith("__c", StringComparison.OrdinalIgnoreCase) ? entity[..^1] + ChangeSuffix : entity + ChangeSuffix;

    private static bool Captures(string entity)
    {
        if (entity == null) return false;
        var name = ChangeEventOf(entity);
        foreach (var t in TriggerDispatcher.RegisteredTriggers)
            if (string.Equals(t.SObjectName, name, StringComparison.OrdinalIgnoreCase) && t.Events.Contains("after insert")) return true;
        return false;
    }

    private static Dictionary<string, object> Snapshot(SObject record)
    {
        var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var (field, value) in record.RawFields)
        {
            if (value == null || value is string { Length: 0 } || Uncaptured.Contains(field) || FormulaRuntime.IsCalculated(record.ApiName, field)) continue;
            values[SecurityRuntime.FieldOf(record.ApiName, field)?.getName() ?? field] = value;
        }
        return values;
    }

    internal static List<T> Capture<T>(List<SObject> records, string operation, Func<List<T>> run) where T : Database.SaveResult
    {
        if (records == null || records.Count == 0 || (Test.Running && !captureInTest) || !TriggerDispatcher.HasTriggers || !records.Any(r => Captures(r?.ApiName))) return run();
        var before = new Dictionary<ID, Dictionary<string, object>>();
        if (operation is "update" or "upsert")
            foreach (var r in records)
                if (r?.Id != null && Captures(r.ApiName) && SecurityRuntime.Stored(r.Id) is { } stored) before[r.Id] = Snapshot(stored);
        var mark = sequence;
        List<T> results;
        try { results = run(); }
        catch { queue.RemoveAll(p => p.Sequence > mark && p.Change); throw; }
        if (results == null) return null;

        for (var i = 0; i < results.Count && i < records.Count; i++)
        {
            var entity = records[i]?.ApiName;
            if (results[i]?.isSuccess() != true || !Captures(entity)) continue;
            var id = results[i].getId() ?? records[i].Id;
            if (id == null) continue;
            var prior = before.GetValueOrDefault(id);
            var kind = operation switch
            {
                "insert" => "CREATE", "update" => "UPDATE", "delete" => "DELETE", "undelete" => "UNDELETE",
                _ => prior != null ? "UPDATE" : "CREATE"
            };
            var now = kind == "DELETE" ? new Dictionary<string, object>() : SecurityRuntime.Stored(id) is { } stored ? Snapshot(stored) : new Dictionary<string, object>();
            Enqueue(entity, id, kind, prior ?? new Dictionary<string, object>(), now);
        }
        if (!Test.Running && Current == null) DeliverAll();
        return results;
    }

    private static bool SameValue(object a, object b) =>
        SoqlCompat.IsNumber(a) && SoqlCompat.IsNumber(b) ? SoqlCompat.Number(a) == SoqlCompat.Number(b) : Equals(a, b) || a != null && b != null && a.ToString() == b.ToString();

    private static void Enqueue(string entity, ID id, string kind, Dictionary<string, object> prior, Dictionary<string, object> now)
    {
        var change = SchemaCatalog.NewSObject(ChangeEventOf(entity));
        var header = new EventBus.ChangeEventHeader { entityName = entity, changeType = kind, changeOrigin = "com/salesforce/api/soap/62.0;client=Apex/" };
        header.recordIds.add(id.ToString());
        if (kind == "UPDATE")
        {
            foreach (var (field, value) in now)
            {
                if (prior.TryGetValue(field, out var old) && SameValue(old, value)) continue;
                header.changedFields.add(field);
                change.PutInternal(field, value);
            }
            foreach (var field in prior.Keys.Where(f => !now.ContainsKey(f)))
            {
                header.changedFields.add(field);
                header.nulledFields.add(field);
            }
            if (header.changedFields.All(f => f is "LastModifiedDate" or "LastModifiedById")) return;
        }
        else foreach (var (field, value) in now) change.PutInternal(field, value);

        if (transactionKey == null) { transactionKey = Guid.NewGuid().ToString(); commitNumber = Datetime.now().getTime() * 1000000; }
        header.transactionKey = transactionKey;
        header.sequenceNumber = ++changeSequence;
        header.commitTimestamp = Datetime.now().getTime();
        header.commitNumber = commitNumber;
        header.commitUser = UserInfo.getUserId().ToString();
        change.PutInternal("ChangeEventHeader", header);
        change.PutInternal("ReplayId", (++replay).ToString(CultureInfo.InvariantCulture));
        queue.Add(new Pending { Event = change, Sequence = ++sequence, AfterCommit = true, Change = true });
    }
}
