using System.Runtime.CompilerServices;

namespace Apex.System;

public static partial class StatusCode
{
    public const string OPERATION_WITH_CALLBACK_ENQUEUED = "OPERATION_WITH_CALLBACK_ENQUEUED";
}

public static partial class EventBusRuntime
{
    private static readonly ConditionalWeakTable<SObject, StrongBox<ID>> EventIds = new();
    private static readonly Dictionary<string, (int Prefix, int Count)> Counters = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, (int Retries, string Error)> RetryState = new(StringComparer.OrdinalIgnoreCase);
    internal static bool WithCallback;
    private static readonly HashSet<string> Records = new(StringComparer.OrdinalIgnoreCase) { "Account", "Contact", "Lead", "Opportunity", "Case", "Task", "Event", "User", "Campaign" };

    private static void ResetDelivery()
    {
        Counters.Clear();
        RetryState.Clear();
        WithCallback = false;
    }

    private static ID EventId(string name, int n)
    {
        var prefix = Counters.TryGetValue(name, out var c) ? c.Prefix : Counters.Count;
        Counters.TryAdd(name, (prefix, 0));
        return ID.valueOf("e" + (prefix % 100).ToString("00") + "xx" + n.ToString("0000000000"));
    }

    internal static void Clear() => queue.Clear();

    internal static ID IdOf(SObject e) => EventIds.TryGetValue(e, out var id) ? id.Value : null;

    internal static T Given<T>(T value) where T : class => value ?? throw new NullPointerException("Attempt to de-reference a null object");

    private static bool CheckPublishable(List<SObject> events)
    {
        var mixed = false;
        foreach (var e in events)
        {
            var name = e?.ApiName;
            if (name == null) continue;
            if (name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || name.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) || Records.Contains(name))
                throw new UnexpectedException("The specified sObject or list of sObjects contains objects that aren’t platform events. You can publish only platform event objects using EventBus.publish. Ensure the type of the specified sObject is a platform event.");
            mixed |= AfterCommit(name);
        }
        return mixed;
    }

    private static void Reword(SObject e, List<Database.Error> errors)
    {
        if (!IsEvent(e.ApiName)) return;
        foreach (var error in errors)
        {
            if (error.statusCode == StatusCode.REQUIRED_FIELD_MISSING && error.fields is { Count: > 0 }) error.message = "You must enter a value: " + string.Join(", ", error.fields);
            else if (error.statusCode == StatusCode.STRING_TOO_LONG) error.message = "Value too long for field";
            else if (error.statusCode == StatusCode.NUMBER_OUTSIDE_VALID_RANGE) error.message = "Invalid number";
        }
    }

    private static Database.SaveResult Enqueued(SObject source, SObject copy, string uuid, int index)
    {
        var result = new Database.SaveResult { success = true };
        if (IsEvent(copy.ApiName))
        {
            if (source.GetStoredField("EventUuid") == null) source.PutInternal("EventUuid", uuid);
            result.id = EventId(copy.ApiName, index + 1).ToString();
            var (prefix, count) = Counters[copy.ApiName];
            Counters[copy.ApiName] = (prefix, count + 1);
            EventIds.AddOrUpdate(copy, new StrongBox<ID>(EventId(copy.ApiName, count + 1)));
        }
        else if (StandardEventPrefix(copy.ApiName) is { } known) result.id = ID.valueOf(known + "xx" + (index + 1).ToString("0000000000")).ToString();
        result.errors.add(new Database.Error { statusCode = WithCallback ? StatusCode.OPERATION_WITH_CALLBACK_ENQUEUED : StatusCode.OPERATION_ENQUEUED, message = uuid });
        return result;
    }

    // Test.stopTest() delivers one round; whatever that round leaves waits for deliver().
    internal static void DeliverForTest()
    {
        if (Test.Running) Deliver();
        else DeliverAll();
    }

    // Events published since a retry or checkpoint join the batch that is waiting.
    private static void DeliverGroup(Pending[] group, global::System.Collections.Generic.List<Pending> requeued)
    {
        var triggers = TriggerDispatcher.RegisteredTriggers.Where(t =>
            string.Equals(t.SObjectName, group[0].Event.ApiName, StringComparison.OrdinalIgnoreCase) && t.Events.Contains("after insert")).ToArray();
        foreach (var trigger in triggers)
            foreach (var chunk in group.Where(p => p.Trigger == null || p.Trigger == trigger.Name).Chunk(BatchSize)) Run(trigger, chunk, requeued);
        var fresh = group.Where(p => p.Trigger == null).Select(p => p.Event).ToArray();
        if (fresh.Length > 0) FlowRuntime.DeliverEvents(fresh);
    }

    private static (int Retries, string Error) StateOf(TriggerRegistration trigger, Pending first) =>
        !Test.Running ? (first.Retries, first.LastError) : RetryState.TryGetValue(trigger.Name, out var s) ? s : (0, null);

    private static void Retried(TriggerRegistration trigger, EventBus.TriggerContext context, Pending[] chunk, string error, global::System.Collections.Generic.List<Pending> requeued)
    {
        // A checkpoint set before the exception wins: delivery resumes after it.
        if (context.Checkpoint >= 0) { Requeue(chunk.Skip(context.Checkpoint + 1), trigger, 0, null, requeued); return; }
        if (context.retries >= MaxRetries) { RetryState.Remove(trigger.Name); return; }
        RetryState[trigger.Name] = (context.retries + 1, error);
        Requeue(chunk, trigger, context.retries + 1, error, requeued);
    }
}

public static partial class EventBus
{
    private static UnexpectedException CallbackRefused() => new("Something went wrong while attempting to publish events with a callback. Try again later.");

    private static List<Database.SaveResult> PublishWithCallback(List<SObject> events)
    {
        EventBusRuntime.WithCallback = true;
        try { return EventBusRuntime.Publish(events, false); }
        finally { EventBusRuntime.WithCallback = false; }
    }

    internal static void DropAll()
    {
        RunCallbacks(true);
        EventBusRuntime.Clear();
    }
}
