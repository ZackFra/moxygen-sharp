using System.Reflection;
using System.Text.RegularExpressions;

namespace Apex.System;

internal static partial class Wide12CCompat
{
    private static readonly Dictionary<string, string> ApexNames = new()
    {
        ["string"] = "String", ["int"] = "Integer", ["long"] = "Long", ["decimal"] = "Decimal", ["double"] = "Double",
        ["bool"] = "Boolean", ["object"] = "Object", ["ID"] = "Id", ["DateTime"] = "Datetime"
    };

    private static bool InBatchWork => AsyncRuntime.IsBatch && Wide6BCompat.BatchPhase is "START" or "EXECUTE";

    internal static Quiddity Quiddity(Quiddity value) =>
        Test.Running && value is global::Apex.System.Quiddity.QUEUEABLE or global::Apex.System.Quiddity.BATCH_APEX or global::Apex.System.Quiddity.FUTURE
            or global::Apex.System.Quiddity.SCHEDULED or global::Apex.System.Quiddity.TRANSACTION_FINALIZER_QUEUEABLE
            ? global::Apex.System.Quiddity.RUNTEST_ASYNC : value;

    internal static void CheckFuture(string className, string method, string parameters)
    {
        if (AsyncRuntime.IsFuture || InBatchWork)
            throw new AsyncException("Future method cannot be called from a future or batch method: " + className + "." + method.TrimStart('@') + "(" + Signature(parameters) + ")");
        if (AsyncRuntime.IsBatch || CorpusApiRuntime.InFinalizer)
            if (Limits.getFutureCalls() >= Limits.getLimitFutureCalls())
                throw new LimitException("Too many future calls: " + (Limits.getFutureCalls() + 1));
    }

    // Renders generated C# parameters as the Apex types Salesforce names in its message.
    private static string Signature(string parameters)
    {
        if (string.IsNullOrWhiteSpace(parameters)) return "";
        var types = new global::System.Collections.Generic.List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i <= parameters.Length; i++)
        {
            var c = i < parameters.Length ? parameters[i] : ',';
            if (c == '<') depth++;
            else if (c == '>') depth--;
            else if (c == ',' && depth == 0)
            {
                var type = Regex.Replace(parameters.Substring(start, i - start).Trim(), @"\s+@?\w+$", "");
                type = Regex.Replace(type, @"(?:global::)?(?:Apex\.System\.|System\.)", "").Replace("?", "");
                types.Add(Regex.Replace(type, @"\w+", m => ApexNames.TryGetValue(m.Value, out var apex) ? apex : m.Value));
                start = i + 1;
            }
        }
        return string.Join(", ", types);
    }

    internal static void CheckBatch(int scope)
    {
        if (scope < 1) throw new InvalidParameterValueException("batchSize must be greater than or equal to one");
        AsyncRuntime.CheckFlexQueue();
        if (AsyncRuntime.IsFuture || InBatchWork)
            throw new AsyncException("Database.executeBatch cannot be called from a batch start, batch execute, or future method.");
    }

    internal static bool HoldsBatch => Test.Running && AsyncRuntime.Draining && AsyncRuntime.IsScheduled;

    internal static void CheckQueueableLimit()
    {
        if ((Limits.getLimitQueueableJobs() == 1 || Test.Running) && Limits.EnqueuedJobs >= Limits.getLimitQueueableJobs())
            throw new LimitException("Too many queueable jobs added to the queue: " + (Limits.EnqueuedJobs + 1));
    }

    internal static T InQueue<T>(string method, T value) =>
        CorpusApiRuntime.QueueDepth > 0 ? value : throw new AsyncException(method + " is not allowed outside a Queueable of Finalizer execution");

    // ---------- Batch phases ----------

    internal static void BatchStarted(ID jobId, object start, int rows, int size)
    {
        var chunks = (int)((rows + (long)size - 1) / size);
        if (Test.Running && chunks > 1)
            throw new UnexpectedException("No more than one executeBatch can be called from within a test method. Please make sure the iterable returned from your start method matches the batch size, resulting in one executeBatch invocation.");
        var job = AsyncRuntime.Find(jobId);
        if (job != null)
        {
            job.Status = "Processing";
            job.TotalJobItems = chunks;
        }
        if (start is Database.QueryLocator && rows > 0) { AsyncRuntime.AddWorker(jobId); AsyncRuntime.RecordProgress(jobId, null, 0); }
        NextPhase();
    }

    internal static void NextPhase()
    {
        AsyncRuntime.RunNested();
        Limits.NextPhase();
    }

    internal static void BatchFinishing(ID jobId)
    {
        AsyncRuntime.StampCompletion(jobId);
        var job = AsyncRuntime.Find(jobId);
        if (job != null)
        {
            job.Status = "Completed";
            job.JobItemsProcessed = job.TotalJobItems;
        }
        NextPhase();
    }

    internal static void RunChunk(MethodInfo execute, object batch, object context, object chunk)
    {
        if (context is not JobContext job || !AsyncRuntime.IsBatch)
        {
            execute?.Invoke(batch, new[] { context, chunk });
            return;
        }
        var tracked = AsyncRuntime.Find(job.getJobId());
        job.Child = tracked?.WorkerId;
        try { execute?.Invoke(batch, new[] { context, chunk }); }
        finally { job.Child = null; }
        if (tracked != null) tracked.JobItemsProcessed++;
        NextPhase();
    }

    internal static void CheckSchedule(string jobName, string cron, Datetime next)
    {
        if (jobName == null) throw new UnexpectedException("Name cannot be null.");
        var f = cron.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        if (!Regex.IsMatch(f[0], @"^\d+$") || !Regex.IsMatch(f[1], @"^\d+$"))
            throw new StringException("Seconds and minutes must be specified as integers: " + cron);
        if (f[3] == "?" && f[5] == "?") throw new StringException("'?' can only be specified for Day-of-Month -OR- Day-of-Week.");
        if (f[3] != "?" && f[5] != "?") throw new StringException("Support for specifying both a day-of-week AND a day-of-month parameter is not implemented.");
        if (next == null) throw new AsyncException("Based on configured schedule, the given trigger 'SCHEDULED_APEX_JOB_TYPE.000000000000000' will never fire.");
    }
}

internal sealed partial class JobContext
{
    internal ID Child;
}

public static partial class Limits
{
    // Only enqueueJob calls count toward the one-job limit of asynchronous contexts.
    internal static int EnqueuedJobs;
    internal static void RecordEnqueued() { EnqueuedJobs++; queueableJobs++; asyncCalls++; pendingWork = true; }
    internal static void ForgetEnqueued() => EnqueuedJobs = 0;
    internal static void NextPhase() => reset();
}

public static partial class AsyncRuntime
{
    public static void CheckFuture(string className, string method, string parameters) => Wide12CCompat.CheckFuture(className, method, parameters);

    internal static TrackedAsyncJob Find(ID id)
    {
        for (var i = History.Count - 1; i >= 0; i--) if (History[i].Id == id) return History[i];
        return null;
    }

    // Test.stopTest() runs a scheduled job without advancing its AsyncApexJob row.
    private static bool StaysQueued(TrackedAsyncJob job, string status) =>
        Test.Running && job.CronTriggerId != null && status is "Processing" or "Completed";

    private static void MarkAborted(TrackedAsyncJob job)
    {
        job.Status = "Aborted";
        if (job.CronTriggerId != null) return;
        job.CompletedDate = Datetime.now();
        job.ExtendedStatus = "job " + job.Id + " aborted";
    }

    internal static void HideScheduledJob(ID triggerId)
    {
        foreach (var trigger in CronTriggers)
            if (trigger.Id == triggerId) History.RemoveAll(j => j.Id == trigger.AsyncJobId);
    }

    internal static void QueueScheduledBatch(ID jobId, string className)
    {
        if (!CronTriggers.Any(t => t.AsyncJobId == jobId && t.Aborted)) BeginJob(AsyncJobKind.Batch, className, null);
    }

    internal static void Settle(ID jobId, global::System.Exception failure) =>
        Mark(jobId, failure == null ? "Completed" : "Failed", failure?.Message);

    private static readonly global::System.Collections.Generic.List<QueuedJob> Nested = new();

    // Queueables submitted by start() or execute() run before the next batch phase.
    private static bool HoldNested(QueuedJob job)
    {
        if (!draining || !Test.Running || !IsBatch || Wide6BCompat.BatchPhase is not ("START" or "EXECUTE") || job.Id == null || Find(job.Id)?.JobType != "Queueable") return false;
        Nested.Add(job);
        return true;
    }

    internal static void RunNested()
    {
        while (Nested.Count > 0)
        {
            var queued = Nested[0];
            Nested.RemoveAt(0);
            if (IsAborted(queued.Id)) continue;
            var (depth, phase, scope) = (batchDepth, Wide6BCompat.BatchPhase, Wide6BCompat.BatchScope);
            batchDepth = 0;
            Mark(queued.Id, "Processing");
            try
            {
                using (SecurityRuntime.ResumeAs(queued.User)) queued.Action();
                Mark(queued.Id, "Completed");
            }
            catch (Exception ex)
            {
                Mark(queued.Id, "Failed", ex.Message);
                throw;
            }
            finally
            {
                batchDepth = depth;
                (Wide6BCompat.BatchPhase, Wide6BCompat.BatchScope) = (phase, scope);
            }
        }
    }
}

public static partial class CorpusApiRuntime
{
    private static readonly Dictionary<ID, (int Depth, int? Max, int? Delay)> Chains = new();
    internal static int? ChainDelay;

    // Returns the depth, limit and delay a new queueable starts with.
    internal static (int Depth, int? Max, int? Delay) Chain(int? delay)
    {
        if (delay > 10) throw new InvalidParameterValueException("Delay must be less than or equal to 10 minutes");
        if (delay < 0) throw new InvalidParameterValueException("Delay must be greater than or equal to 0 minutes");
        var max = pendingOptions?.MaximumQueueableStackDepth;
        if (!inQueueable) return (1, max, delay);
        if (MaxQueueDepth != null && max != null) throw new AsyncException("Cannot reset Maximum Queueable Stack Depth in a queueable");
        max ??= MaxQueueDepth;
        if (max != null ? QueueDepth >= max : Test.Running) throw new AsyncException("Maximum stack depth has been reached.");
        return (QueueDepth + 1, max, delay);
    }

    internal static void Remember(ID jobId, (int Depth, int? Max, int? Delay) chain) => Chains[jobId] = chain;

    private static void EnterChain(ID jobId)
    {
        (QueueDepth, MaxQueueDepth, ChainDelay) = Chains.Remove(jobId, out var known) ? known : (1, null, null);
    }
}
