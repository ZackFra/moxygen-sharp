using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Apex.System;

// Asynchronous Apex behavior observed on a live org.
internal static class Wide21DCompat
{
    internal static void CheckOptions(AsyncOptions options)
    {
        if (options == null) throw new NullPointerException("Argument 2 cannot be null");
        if (options.MaximumQueueableStackDepth is < 0) throw new InvalidParameterValueException("System.InvalidParameterValueException: Stack depth must be greater than 0");
        if (options.MaximumQueueableStackDepth == 0) throw new AsyncException("Maximum stack depth has been reached.");
    }

    internal static int BatchSize(int? scope) => scope ?? throw new InvalidParameterValueException("batchSize must not be null");

    internal static void CheckStart(object start, bool hasStart)
    {
        if (start == null && hasStart) throw new UnexpectedException("Start did not return a valid iterable object.");
    }

    internal static void CheckJobName(string jobName)
    {
        if (jobName == null) return;
        if (string.IsNullOrWhiteSpace(jobName)) throw new UnexpectedException("Job name cannot be empty.");
        if (jobName.Length > 255) throw new UnexpectedException("Job Name: data value too large: " + jobName + " (max length=255)");
        if (AsyncRuntime.TrackedCronTriggers.Any(t => !t.Aborted && t.State == "WAITING" && string.Equals(t.JobName, jobName, StringComparison.Ordinal)))
            throw new AsyncException("The Apex job named \"" + jobName + "\" is already scheduled for execution.");
    }

    // A signature stays taken until its job has run, even when the job was aborted or rolled back.
    internal static bool SignatureHeld(ID job) => AsyncRuntime.Find(job)?.Status is null or "Queued" or "Aborted";

    internal static int SignatureBytes(char kind, string value)
    {
        if (value == null) throw new InvalidParameterValueException("Cannot add null to a deduplication signature");
        return kind == 'n' ? 4 : global::System.Text.Encoding.UTF8.GetByteCount(value);
    }

    internal static void CheckSignature(int bytes)
    {
        if (bytes > 32) throw new DuplicateMessageException("Deduplication signature exceeds the maximum length of 32 bytes");
    }
}

public partial class QueueableDuplicateSignature
{
    public partial class QueueableDuplicateSignatureBuilder
    {
        private int bytes;
    }
}

public partial class Database
{
    public static ID executeBatch(object batch, ApexInteger scope) => executeBatch(batch, Wide21DCompat.BatchSize(scope is null ? null : scope.v));
}

public sealed partial class TrackedAsyncJob
{
    public string LastProcessed { get; set; }
    public int? LastProcessedOffset { get; set; }
}

public sealed partial class TrackedCronTrigger
{
    public string TimeZone { get; set; }
}

internal sealed partial class CronSchedule
{
    private static readonly Regex Letters = new(@"^[A-Z]+$", RegexOptions.Compiled);

    private string[] Fields()
    {
        if (expression == null) throw new StringException("cron expression cannot be 'null'");
        var f = expression.ToUpperInvariant().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < f.Length && i < 7; i++)
        {
            if (i is 4 or 5 || !Letters.IsMatch(f[i]) || f[i] is "L" or "LW") continue;
            if (f[i].Length < 3) throw new StringException($"Illegal cron expression format (java.lang.StringIndexOutOfBoundsException: Range [0, 3) out of bounds for length {f[i].Length})");
            throw new StringException($"Illegal characters for this position: '{f[i][..3]}'");
        }
        if (f.Length < 6) throw new StringException("Unexpected end of expression.");
        if (f.Length > 7) f = f[..7];
        if (f.Any(p => !Syntax.IsMatch(p))) throw Invalid();
        return f;
    }

    private StringException BadValue(string text, int min, int max, string[] names)
    {
        if (names != null && Letters.IsMatch(text))
            return new StringException($"Invalid {(names == Months ? "Month" : "Day-of-Week")} value: '{text}'");
        if (!int.TryParse(text, out _)) return Invalid();
        var message = (min, max) switch
        {
            (0, 59) => "Minute and Second values must be between 0 and 59",
            (0, 23) => "Hour values must be between 0 and 23",
            (1, 31) => "Day of month values must be between 1 and 31",
            (1, 12) => "Month values must be between 1 and 12",
            (1, 7) => "Day-of-Week values must be between 1 and 7",
            (1, 5) => "A numeric value between 1 and 5 must follow the '#' option",
            _ => null
        };
        return message == null ? Invalid() : new StringException(message);
    }
}

public static partial class Limits
{
    private static int runAsCalls;

    private static int AsyncCallLimit => AsyncRuntime.IsBatch || CorpusApiRuntime.InFinalizer ? 1 : IsAsync ? 51 : 200;

    internal static void RecordAsyncCall() { asyncCalls++; pendingWork = true; }

    internal static void RecordRunAs() => runAsCalls++;

    private static void CountFuture()
    {
        if (Test.Running && futureCalls >= getLimitFutureCalls()) throw new LimitException("Too many future calls: " + (futureCalls + 1));
        futureCalls++;
        asyncCalls++;
    }

    // Aborting a job costs one DML statement and one row.
    internal static void RecordAbort()
    {
        dmlStatements++;
        dmlRows++;
        enforce(dmlStatements, getLimitDmlStatements(), "Too many DML statements: " + dmlStatements);
        enforce(dmlRows, getLimitDmlRows(), "Too many DML rows: " + dmlRows);
    }
}

public static partial class AsyncRuntime
{
    private sealed class AsyncMark
    {
        public int Jobs, Crons;
        public global::System.Collections.Generic.List<(TrackedAsyncJob Job, string Status, Datetime Done, string Extended)> Aborted = new();
        public global::System.Collections.Generic.List<(TrackedCronTrigger Trigger, Datetime Next)> AbortedCrons = new();
    }

    private static readonly ConditionalWeakTable<Savepoint, AsyncMark> Marks = new();
    private static readonly global::System.Collections.Generic.List<AsyncMark> Open = new();

    private static void ForgetMarks() => Open.Clear();

    internal static void MarkSavepoint(Savepoint savepoint)
    {
        if (savepoint == null || !Test.Running) return;
        var mark = new AsyncMark { Jobs = jobCount, Crons = cronCount };
        Marks.AddOrUpdate(savepoint, mark);
        if (Open.Count > 200) Open.RemoveAt(0);
        Open.Add(mark);
    }

    private static void BeforeAbort(ID id)
    {
        foreach (var mark in Open)
        {
            var target = id;
            foreach (var t in CronTriggers)
            {
                if (t.Id != id) continue;
                if (!t.Aborted) mark.AbortedCrons.Add((t, t.NextFireTime));
                target = t.AsyncJobId;
            }
            if (Find(target) is { } job && job.Status != "Aborted") mark.Aborted.Add((job, job.Status, job.CompletedDate, job.ExtendedStatus));
        }
    }

    private static long Ordinal(ID id) => long.TryParse(id.to15().AsSpan(3), out var n) ? n : 0;

    // Rolling back drops the jobs queued since the savepoint, except futures, and undoes aborts.
    internal static void RollbackTo(Savepoint savepoint)
    {
        if (savepoint == null || !Marks.TryGetValue(savepoint, out var mark)) return;
        var floor = Wide8ACompat.FirstSavedId + mark.Jobs;
        var dropped = new HashSet<ID>();
        foreach (var t in CronTriggers)
            if (Ordinal(t.Id) > mark.Crons) dropped.Add(t.AsyncJobId);
        CronTriggers.RemoveAll(t => Ordinal(t.Id) > mark.Crons);
        foreach (var job in History)
            if (job.JobType != "Future" && Ordinal(job.Id) > floor) dropped.Add(job.Id);
        if (dropped.Count > 0)
        {
            History.RemoveAll(j => dropped.Contains(j.Id));
            Nested.RemoveAll(j => j.Id != null && dropped.Contains(j.Id));
            var kept = Jobs.Where(j => j.Id == null ? j.Owner == null || !dropped.Contains(j.Owner) : !dropped.Contains(j.Id)).ToArray();
            Jobs.Clear();
            foreach (var j in kept) Jobs.Enqueue(j);
        }

        for (var i = mark.Aborted.Count - 1; i >= 0; i--)
        {
            var (job, status, done, extended) = mark.Aborted[i];
            (job.Status, job.CompletedDate, job.ExtendedStatus) = (status, done, extended);
        }
        foreach (var (t, next) in mark.AbortedCrons) (t.Aborted, t.NextFireTime) = (false, next);
        var at = Open.IndexOf(mark);
        if (at >= 0) Open.RemoveRange(at + 1, Open.Count - at - 1);
        mark.Aborted.Clear();
        mark.AbortedCrons.Clear();
    }

    internal static void EnqueueOwned(ID owner, Action job)
    {
        Jobs.Enqueue(new QueuedJob { Action = job, User = SecurityRuntime.RunAsUser, Owner = owner });
    }

    internal static void CheckFlexQueue()
    {
        if (!Test.Running || History.Count < 100) return;
        FlexQueue.Prune();
        if (FlexQueue.Order.Count >= 100)
            throw new AsyncException("You've exceeded the limit of 100 jobs in the flex queue for org " + UserInfo.getOrganizationId().to15() + ". Wait for some of your batch jobs to finish before adding more. To monitor and reorder jobs, use the Apex Flex Queue page in Setup.");
    }

    internal static void RecordProgress(ID jobId, global::System.Collections.Generic.List<object> rows, int done)
    {
        if (Find(jobId) is not { WorkerId: not null } job) return;
        if (done == 0) (job.LastProcessed, job.LastProcessedOffset) = ("000000000000000", -1);
        else (job.LastProcessed, job.LastProcessedOffset) = ((rows[done - 1] as SObject)?.Id?.to15(), done);
    }

    private sealed partial class QueuedJob
    {
        public ID Owner { get; init; }
    }
}
