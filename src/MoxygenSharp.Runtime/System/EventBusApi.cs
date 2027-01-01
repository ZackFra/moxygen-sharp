namespace Apex.System;

public static partial class EventBus
{
    private static readonly global::System.Collections.Generic.List<(string[] Uuids, object Callback)> Callbacks = new();

    internal static void Reset() => Callbacks.Clear();

    public static Database.SaveResult publish(SObject eventRecord, object callback) =>
        callback == null ? publish(eventRecord) : publish(new List<SObject> { eventRecord ?? throw new NullPointerException("Argument cannot be null.") }, callback).get(0);

    public static List<Database.SaveResult> publish(List<SObject> eventRecords, object callback)
    {
        if (callback == null) return publish(eventRecords);
        if (callback is not (EventPublishSuccessCallback or EventPublishFailureCallback))
            throw new IllegalArgumentException("Callback must implement EventBus.EventPublishSuccessCallback or EventBus.EventPublishFailureCallback.");
        eventRecords ??= new List<SObject>();
        var results = EventBusRuntime.Publish(eventRecords, false);
        var uuids = new global::System.Collections.Generic.List<string>();
        for (var i = 0; i < results.Count; i++)
        {
            if (!results[i].isSuccess()) continue;
            var uuid = getOperationId(results[i]);
            if (eventRecords[i].GetStoredField("EventUuid") == null) eventRecords[i].PutInternal("EventUuid", uuid);
            uuids.Add(uuid);
        }

        if (uuids.Count > 0) Callbacks.Add((uuids.ToArray(), callback));
        if (!Test.Running && EventBusRuntime.Current == null) EventBusRuntime.DeliverAll();
        return results;
    }

    public static Database.SaveResult publishWithAccessLevel(SObject eventRecord, System.AccessLevel level) => publish(eventRecord);
    public static List<Database.SaveResult> publishWithAccessLevel(List<SObject> eventRecords, System.AccessLevel level) => publish(eventRecords);

    internal static bool HasCallbacks => Callbacks.Count > 0;

    internal static void RunCallbacks(bool fail)
    {
        var batch = Callbacks.ToArray();
        Callbacks.Clear();
        if (fail) EventBusRuntime.Drop(batch.SelectMany(c => c.Uuids).ToHashSet());
        foreach (var (ids, callback) in batch)
        {
            var uuids = new List<string>(ids);
            if (fail) (callback as EventPublishFailureCallback)?.onFailure(new FailureResult(uuids));
            else (callback as EventPublishSuccessCallback)?.onSuccess(new SuccessResult(uuids));
        }
    }

    public static TestEventBroker getTestEventBroker() => Test.getEventBus();

    public class TestEventBroker
    {
        public void deliver() => EventBusRuntime.Deliver();
        public void fail() => RunCallbacks(true);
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
