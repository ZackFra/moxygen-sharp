namespace Apex.System;

public static class EventBus
{
    private static readonly global::System.Collections.Generic.List<(SObject[] Events, object Callback)> Pending = new();
    internal static int Published;
    private static long replay;

    internal static void Reset() { Pending.Clear(); Published = 0; replay = 0; }

    public static Database.SaveResult publish(SObject eventRecord) => publish(new List<SObject> { eventRecord }).get(0);

    public static List<Database.SaveResult> publish(List<SObject> eventRecords)
    {
        eventRecords ??= new List<SObject>();
        Stamp(eventRecords);
        Limits.RecordImmediateDml();
        Published += eventRecords.Count;
        return Database.insert(eventRecords);
    }

    public static Database.SaveResult publish(SObject eventRecord, object callback) => publish(new List<SObject> { eventRecord }, callback).get(0);

    public static List<Database.SaveResult> publish(List<SObject> eventRecords, object callback)
    {
        if (callback == null) return publish(eventRecords);
        if (callback is not (EventPublishSuccessCallback or EventPublishFailureCallback))
            throw new IllegalArgumentException("Callback must implement EventBus.EventPublishSuccessCallback or EventBus.EventPublishFailureCallback.");
        eventRecords ??= new List<SObject>();
        Stamp(eventRecords);
        Limits.RecordImmediateDml();
        Published += eventRecords.Count;
        Pending.Add((eventRecords.ToArray(), callback));
        var results = new List<Database.SaveResult>(eventRecords.Select(_ => new Database.SaveResult { success = true, id = "e00xx0000000001" }));
        if (!Test.Running) Deliver();
        return results;
    }

    public static Database.SaveResult publishWithAccessLevel(SObject eventRecord, System.AccessLevel level) => publish(eventRecord);
    public static List<Database.SaveResult> publishWithAccessLevel(List<SObject> eventRecords, System.AccessLevel level) => publish(eventRecords);

    private static void Stamp(IEnumerable<SObject> events)
    {
        foreach (var e in events)
        {
            if (e == null) continue;
            if (e.GetStoredField("EventUuid") == null) e.put("EventUuid", Guid.NewGuid().ToString());
            if (e.GetStoredField("ReplayId") == null) e.put("ReplayId", (++replay).ToString());
        }
    }

    internal static void Deliver(bool fail = false)
    {
        var batch = Pending.ToArray();
        Pending.Clear();
        foreach (var (events, callback) in batch)
        {
            var uuids = new List<string>(events.Select(e => Convert.ToString(e.GetStoredField("EventUuid"))));
            if (fail)
            {
                (callback as EventPublishFailureCallback)?.onFailure(new FailureResult(uuids));
                continue;
            }

            Database.insert(new List<SObject>(events));
            (callback as EventPublishSuccessCallback)?.onSuccess(new SuccessResult(uuids));
        }
    }

    public static TestEventBroker getTestEventBroker() => new();

    public class TestEventBroker
    {
        public void deliver() => Deliver();
        public void fail() => Deliver(true);
    }

    public interface EventPublishSuccessCallback { void onSuccess(SuccessResult result); }
    public interface EventPublishFailureCallback { void onFailure(FailureResult result); }

    public abstract class EventPublishResult
    {
        private readonly List<string> uuids;
        internal EventPublishResult(List<string> uuids) { this.uuids = uuids; }
        public List<string> getEventUuids() => uuids;
    }

    public class SuccessResult : EventPublishResult { internal SuccessResult(List<string> uuids) : base(uuids) { } }
    public class FailureResult : EventPublishResult { internal FailureResult(List<string> uuids) : base(uuids) { } }

    public class ChangeEventHeader
    {
        public string entityName { get; set; }
        public List<string> recordIds { get; set; } = new();
        public string changeType { get; set; }
        public string changeOrigin { get; set; }
        public string transactionKey { get; set; }
        public int? sequenceNumber { get; set; }
        public bool? isTransactionEnd { get; set; }
        public long? commitTimestamp { get; set; }
        public long? commitNumber { get; set; }
        public string commitUser { get; set; }
        public List<string> nulledFields { get; set; } = new();
        public List<string> diffFields { get; set; } = new();
        public List<string> changedFields { get; set; } = new();

        public string getEntityName() => entityName;
        public List<string> getRecordIds() => recordIds;
        public string getChangeType() => changeType;
        public string getChangeOrigin() => changeOrigin;
        public string getTransactionKey() => transactionKey;
        public int? getSequenceNumber() => sequenceNumber;
        public long? getCommitTimestamp() => commitTimestamp;
        public long? getCommitNumber() => commitNumber;
        public string getCommitUser() => commitUser;
        public List<string> getNulledFields() => nulledFields;
        public List<string> getDiffFields() => diffFields;
        public List<string> getChangedFields() => changedFields;
    }
}
