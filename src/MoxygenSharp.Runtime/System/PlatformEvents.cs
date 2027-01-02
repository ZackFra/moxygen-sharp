using System.Globalization;
using System.Runtime.CompilerServices;

namespace Apex.System;

public static partial class StatusCode
{
    public const string OPERATION_ENQUEUED = "OPERATION_ENQUEUED";
}

public static partial class EventBus
{
    public static Database.SaveResult publish(SObject eventRecord) =>
        EventBusRuntime.Publish(new List<SObject> { eventRecord ?? throw new NullPointerException("Argument cannot be null.") }).get(0);

    public static List<Database.SaveResult> publish(List<SObject> eventRecords) => EventBusRuntime.Publish(eventRecords ?? new List<SObject>());

    public static string getOperationId(Database.SaveResult result) => result?.getErrors().FirstOrDefault()?.getMessage();

    public class RetryableException : Exception
    {
        public RetryableException() { }
        public RetryableException(string message) : base(message) { }
        public RetryableException(global::System.Exception inner) : base(inner) { }
        public RetryableException(string message, global::System.Exception inner) : base(message, inner) { }
    }

    public class InvalidReplayIdException : Exception
    {
        public InvalidReplayIdException() { }
        public InvalidReplayIdException(string message) : base(message) { }
        public InvalidReplayIdException(global::System.Exception inner) : base(inner) { }
        public InvalidReplayIdException(string message, global::System.Exception inner) : base(message, inner) { }
    }

    public class TestBroker : TestEventBroker
    {
        internal TestBroker() { }
    }

    public class TriggerContext
    {
        internal SObject[] Batch;
        internal int Checkpoint = -1;

        internal TriggerContext() { }

        public int retries { get; internal set; }
        public string lastError { get; internal set; }

        public static TriggerContext currentContext() =>
            EventBusRuntime.Current ?? throw new IllegalArgumentException("EventBus.TriggerContext is only available in a platform event trigger.");

        public string getResumeCheckpoint() => Checkpoint < 0 ? null : EventBusRuntime.ReplayId(Batch[Checkpoint]);

        public void setResumeCheckpoint(string resumeReplayId)
        {
            var index = Array.FindIndex(Batch, e => EventBusRuntime.ReplayId(e) == resumeReplayId);
            if (index < 0) throw new InvalidReplayIdException("Invalid Replay ID: " + resumeReplayId);
            Checkpoint = index;
        }
    }
}

public static partial class Test
{
    private static readonly EventBus.TestBroker Broker = new();
    public static EventBus.TestBroker getEventBus() => Broker;
}

public partial class SObjectType
{
    public SObject newSObject(ID recordTypeId, bool loadDefaults)
    {
        var record = newSObject();
        if (recordTypeId != null) record.RecordTypeId = recordTypeId;
        if (!loadDefaults) return record;
        foreach (var token in describe.fields.getMap().Values)
        {
            var field = token.getDescribe();
            var fieldName = field.getName();
            if (field.isCalculated() || record.isSet(fieldName)) continue;
            var value = FieldDefaults.Evaluate(field, record);
            if (value is bool && field.Metadata == null && !field.InternalCreateable) value = null;
            if (value == null && field.getType() == DisplayType.BOOLEAN && field.InternalCreateable) value = false;
            if (value != null) record.put(fieldName, value);
        }

        if (EventBusRuntime.IsEvent(record.ApiName)) record.put("EventUuid", Guid.NewGuid().ToString());
        return record;
    }
}

public static partial class TriggerDispatcher
{
    internal static void FireEventTrigger(TriggerRegistration trigger, IEnumerable<SObject> events)
    {
        var views = new List<SObject>(events.Select(e => e.CopyRecord()));
        foreach (var view in views) view.FreezeForTrigger();
        Frames.Push(new TriggerFrame { IsAfter = true, IsInsert = true, NewRecords = views, NewMap = new Map<ID, SObject>() });
        try { trigger.Body(); }
        finally { Frames.Pop(); }
    }
}

public static partial class EventBusRuntime
{
    private const int BatchSize = 2000;
    private const int MaxRetries = 9;

    private sealed class Pending
    {
        public SObject Event;
        public long Sequence;
        public bool AfterCommit;
        public bool Change;
        public string Trigger;
        public int Retries;
        public string LastError;
    }

    private static readonly Dictionary<string, string> Behaviors = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConditionalWeakTable<Savepoint, StrongBox<long>> Marks = new();
    private static global::System.Collections.Generic.List<Pending> queue = new();
    private static long sequence;
    private static long replay;

    internal static EventBus.TriggerContext Current { get; private set; }
    internal static int Published { get; private set; }

    public static void RegisterBehavior(string eventName, string behavior) => Behaviors[eventName] = behavior;

    internal static bool IsEvent(string name) => name?.EndsWith("__e", StringComparison.OrdinalIgnoreCase) == true;

    internal static string ReplayId(SObject e) => Convert.ToString(e.get("ReplayId"), CultureInfo.InvariantCulture);

    private static bool AfterCommit(string name) =>
        name != null && Behaviors.TryGetValue(name, out var b) && string.Equals(b, "PublishAfterCommit", StringComparison.OrdinalIgnoreCase);

    internal static void Reset()
    {
        queue = new();
        sequence = 0;
        replay = 0;
        Published = 0;
        Current = null;
        EventBus.Reset();
        ResetCapture();
        FlowRuntime.ResetWaits();
    }

    internal static void Drop(HashSet<string> uuids) => queue.RemoveAll(p => uuids.Contains(p.Event.get("EventUuid") as string));

    internal static List<Database.SaveResult> Publish(List<SObject> events, bool deliver = true)
    {
        var results = new List<Database.SaveResult>();
        if (events.Count == 0) return results;
        var asDml = countAsDml;
        countAsDml = false;
        if (!asDml && events.Any(e => e != null && !AfterCommit(e.ApiName))) Limits.RecordPublishImmediate();
        var deferred = events.Count(e => e != null && (asDml || AfterCommit(e.ApiName)));
        if (deferred > 0) Limits.recordDml(deferred);

        var checks = new FieldConstraints.Batch();
        foreach (var source in events)
        {
            if (source == null) throw new NullPointerException("Argument cannot be null.");
            var copy = source.CopyRecord();
            FieldConstraints.ApplyDefaults(new List<SObject> { copy });
            var errors = checks.Check(copy, null);
            Wide8ACompat.CheckStandardEvent(copy, errors);
            if (errors.Count > 0)
            {
                results.add(new Database.SaveResult { success = false, errors = errors });
                continue;
            }

            var uuid = copy.get("EventUuid") as string ?? Guid.NewGuid().ToString();
            copy.PutInternal("EventUuid", uuid);
            copy.PutInternal("ReplayId", (++replay).ToString(CultureInfo.InvariantCulture));
            copy.PutInternal("CreatedById", UserInfo.getUserId());
            copy.PutInternal("CreatedDate", Datetime.now());
            queue.Add(new Pending { Event = copy, Sequence = ++sequence, AfterCommit = AfterCommit(copy.ApiName) });
            Published++;
            var result = new Database.SaveResult { success = true };
            result.errors.add(new Database.Error { statusCode = StatusCode.OPERATION_ENQUEUED, message = uuid });
            results.add(result);
        }

        if (deliver && !Test.Running && Current == null) DeliverAll();
        return results;
    }

    internal static Savepoint Savepoint()
    {
        Limits.recordDml(0);
        Limits.MarkPendingWork();
        return Mark();
    }

    internal static void Rollback(Savepoint savepoint)
    {
        if (savepoint == null) return;
        Limits.recordDml(0);
        Limits.MarkPendingWork();
        Restore(savepoint);
    }

    private static Savepoint Mark()
    {
        var savepoint = Database.InternalSavepoint();
        Marks.AddOrUpdate(savepoint, new StrongBox<long>(sequence));
        return savepoint;
    }

    private static void Restore(Savepoint savepoint)
    {
        Database.InternalRollback(savepoint);
        if (Marks.TryGetValue(savepoint, out var mark)) queue.RemoveAll(p => p.AfterCommit && p.Sequence > mark.Value);
    }

    internal static void DeliverAll()
    {
        for (var round = 0; (queue.Count > 0 || EventBus.HasCallbacks) && round < 20; round++) Deliver();
    }

    // One delivery processes the events queued when it starts; events published
    // or rescheduled by subscribers wait for the next delivery.
    internal static void Deliver()
    {
        EventBus.RunCallbacks(false);
        if (queue.Count == 0) return;
        var due = queue;
        queue = new();
        transactionKey = null;
        changeSequence = 0;
        var requeued = new global::System.Collections.Generic.List<Pending>();
        foreach (var group in due.GroupBy(p => (p.Event.ApiName.ToLowerInvariant(), p.Trigger, p.Retries, p.LastError)))
        {
            var triggers = TriggerDispatcher.RegisteredTriggers.Where(t =>
                string.Equals(t.SObjectName, group.Key.Item1, StringComparison.OrdinalIgnoreCase) && t.Events.Contains("after insert") &&
                (group.Key.Trigger == null || t.Name == group.Key.Trigger)).ToArray();
            foreach (var trigger in triggers)
            {
                foreach (var chunk in group.Chunk(BatchSize)) Run(trigger, chunk, requeued);
            }
            if (group.Key.Trigger == null) FlowRuntime.DeliverEvents(group.Select(p => p.Event).ToArray());
        }

        queue.InsertRange(0, requeued);
    }

    private static void Run(TriggerRegistration trigger, Pending[] chunk, global::System.Collections.Generic.List<Pending> requeued)
    {
        var context = new EventBus.TriggerContext
        {
            Batch = chunk.Select(p => p.Event).ToArray(),
            retries = chunk[0].Retries,
            lastError = chunk[0].LastError
        };
        var outer = Current;
        var user = SecurityRuntime.RunAsAutomatedProcess();
        var savepoint = Mark();
        Current = context;
        try
        {
            Limits.Isolate(() => TriggerDispatcher.FireEventTrigger(trigger, context.Batch));
            if (context.Checkpoint >= 0) Requeue(chunk.Skip(context.Checkpoint + 1), trigger, 0, null, requeued);
        }
        catch (EventBus.RetryableException error)
        {
            Restore(savepoint);
            if (context.retries < MaxRetries) Requeue(chunk, trigger, context.retries + 1, error.getMessage(), requeued);
        }
        catch (global::System.Exception error) when (Test.Running && !Wide6DCompat.IsAssertion(error))
        {
            // In a test, a failing subscriber neither reaches the publisher nor undoes its work.
        }
        catch
        {
            Restore(savepoint);
            throw;
        }
        finally
        {
            Current = outer;
            user.Dispose();
        }
    }

    private static void Requeue(IEnumerable<Pending> items, TriggerRegistration trigger, int retries, string error, global::System.Collections.Generic.List<Pending> requeued) =>
        requeued.AddRange(items.Select(p => new Pending { Event = p.Event, Sequence = p.Sequence, Trigger = trigger.Name, Retries = retries, LastError = error }));
}

// Platform event system fields; Trigger.new is dynamically bound.
public partial class SObject
{
    public string ReplayId { get => TextField("ReplayId"); set => put("ReplayId", value); }
    public string EventUuid { get => TextField("EventUuid"); set => put("EventUuid", value); }
}
