using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Apex.System;

public static class NamedCredentials
{
    public static string Resolve(string endpoint)
    {
        if (string.IsNullOrEmpty(endpoint) || !endpoint.StartsWith("callout:", StringComparison.OrdinalIgnoreCase))
        {
            return endpoint;
        }

        var rest = endpoint.Substring("callout:".Length);
        if (string.IsNullOrEmpty(rest))
        {
            return endpoint;
        }

        var slash = rest.IndexOf('/');
        var query = rest.IndexOf('?');
        int split;
        if (slash >= 0 && (query < 0 || slash < query))
        {
            split = slash;
        }
        else if (query >= 0)
        {
            split = query;
        }
        else
        {
            split = rest.Length;
        }

        var name = rest.Substring(0, split);
        if (string.IsNullOrEmpty(name))
        {
            return endpoint;
        }

        var suffix = rest.Substring(split);
        var usable = "https://" + name + ".named-credential.local";
        if (suffix.Length == 0)
        {
            return usable;
        }

        return suffix[0] == '?' ? usable + "/" + suffix : usable + suffix;
    }
}

public partial class HttpRequest
{
    private readonly Map<string, string> headers = new();
    private string endpointValue;
    public string method { get; set; } = "GET";
    public string endpoint
    {
        get => NamedCredentials.Resolve(endpointValue);
        set => endpointValue = value;
    }
    public string body { get; set; }
    public int timeout { get; set; } = 10000;
    public bool compressed { get; set; }

    public void setMethod(string value) { method = value; methodSet = true; }
    public string getMethod() => methodSet || method != "GET" ? method : null;
    public void setEndpoint(string value) => endpointValue = value;
    public string getEndpoint() => endpointValue;
    private Blob binary;

    public void setBody(string value) { body = value; binary = null; }
    public string getBody() => body ?? "";
    public void setBodyAsBlob(Blob value)
    {
        binary = null;
        try { body = value?.toString(); }
        catch (StringException)
        {
            // Binary payloads travel as bytes.
            binary = value;
            body = global::System.Text.Encoding.UTF8.GetString(value.bytes());
        }
    }
    public Blob getBodyAsBlob() => binary ?? Blob.valueOf(body);
    public void setTimeout(int value) => timeout = value;
    public int getTimeout() => timeout;
    public void setCompressed(bool value) => compressed = value;
    public void setHeader(string key, string value) => headers.put(key, value);
    public string getHeader(string key) => headers.get(key);
    public List<string> getHeaderKeys() => HeaderOrder.Keys(headers.keySet());
}

public partial class HttpResponse
{
    private readonly Map<string, string> headers = new();
    public int statusCode { get; set; }
    public string status { get; set; }
    public string body { get; set; }

    public void setStatusCode(int value) => statusCode = value;
    public int getStatusCode() => statusCode;
    public void setStatus(string value) => status = value;
    public string getStatus() => status;
    public void setBody(string value) => body = value;
    public string getBody() => body ?? "";
    public Blob getBodyAsBlob() => Blob.valueOf(body);
    public void setHeader(string key, string value) => headers.put(key, value);
    public string getHeader(string key) => headers.get(key);
    public List<string> getHeaderKeys() => HeaderOrder.Keys(headers.keySet());
}

public interface HTTPCalloutMock : HttpCalloutMock { }

public interface HttpCalloutMock
{
    HttpResponse respond(HttpRequest request);
}

public class Http
{
    public HttpResponse send(HttpRequest request)
    {
        var mock = Test.CalloutMock;
        if (mock == null)
        {
            throw new CalloutException("Methods defined as TestMethod do not support Web service callouts");
        }

        CalloutGuard.Check();
        // Mocks see the endpoint as given, including the callout: form.

        Limits.recordCallout();
        return mock.respond(request);
    }
}

public static partial class Crypto
{
    public static Blob generateDigest(string algorithm, Blob input)
    {
        var bytes = input == null ? Array.Empty<byte>() : input.bytes();
        var hash = (algorithm ?? "SHA-256").Replace("-", string.Empty).ToUpperInvariant() switch
        {
            "MD5" => MD5.HashData(bytes),
            "SHA1" or "SHA" => SHA1.HashData(bytes),
            "SHA256" => SHA256.HashData(bytes),
            "SHA3224" => Sha3.Hash(bytes, 224),
            "SHA3256" => Sha3.Hash(bytes, 256),
            "SHA3384" => Sha3.Hash(bytes, 384),
            "SHA3512" => Sha3.Hash(bytes, 512),
            "SHA512" => SHA512.HashData(bytes),
            _ => throw new SecurityException(algorithm + " MessageDigest not available")
        };
        return Blob.valueOf(hash);
    }

    public static int getRandomInteger() => RandomNumberGenerator.GetInt32(int.MinValue, int.MaxValue);
    public static long getRandomLong() => BitConverter.ToInt64(RandomNumberGenerator.GetBytes(8));

    public static Blob generateAesKey(int size)
    {
        if (size is not (128 or 192 or 256)) throw new InvalidParameterValueException("Invalid size for AES key generation (must be 128, 192, or 256)");
        var key = new byte[size / 8];
        RandomNumberGenerator.Fill(key);
        return Blob.valueOf(key);
    }

    public static Blob encryptWithManagedIV(string algorithm, Blob key, Blob data)
    {
        using var aes = Aes.Create();
        aes.Key = key?.bytes() ?? Array.Empty<byte>();
        aes.GenerateIV();
        var cipher = aes.EncryptCbc(data?.bytes() ?? Array.Empty<byte>(), aes.IV);
        var packed = new byte[aes.IV.Length + cipher.Length];
        Buffer.BlockCopy(aes.IV, 0, packed, 0, aes.IV.Length);
        Buffer.BlockCopy(cipher, 0, packed, aes.IV.Length, cipher.Length);
        return Blob.valueOf(packed);
    }

    public static Blob decryptWithManagedIV(string algorithm, Blob key, Blob data)
    {
        var packed = data?.bytes() ?? Array.Empty<byte>();
        using var aes = Aes.Create();
        aes.Key = key?.bytes() ?? Array.Empty<byte>();
        var iv = packed.Take(16).ToArray();
        var cipher = packed.Skip(16).ToArray();
        return Blob.valueOf(aes.DecryptCbc(cipher, iv));
    }
}

public interface Queueable
{
    void execute(QueueableContext context);
}

public interface QueueableContext
{
    ID getJobId();
}

public interface Batchable<T>
{
    object start(BatchableContext context);
    void execute(BatchableContext context, List<T> scope);
    void finish(BatchableContext context);
}

public interface BatchableContext
{
    ID getJobId();
    ID getChildJobId();
}

public interface Schedulable
{
    void execute(SchedulableContext context);
}

public interface SchedulableContext
{
    ID getTriggerId();
}


public enum AsyncJobKind
{
    Batch,
    Future,
    Queueable,
    Scheduled
}

public sealed class TrackedAsyncJob
{
    public ID Id { get; init; }
    public string JobType { get; init; }
    public string ClassName { get; init; }
    public string MethodName { get; init; }
    public string Status { get; set; }
    public ID CronTriggerId { get; init; }
    public Datetime CreatedDate { get; init; }
    public Datetime CompletedDate { get; set; }
    public int JobItemsProcessed { get; set; }
    public int TotalJobItems { get; set; }
    public int NumberOfErrors { get; set; }
    public string ExtendedStatus { get; set; }
    public ID WorkerId { get; set; }
}

public sealed class TrackedCronTrigger
{
    public ID Id { get; init; }
    public ID CronJobDetailId { get; init; }
    public ID AsyncJobId { get; init; }
    public string JobName { get; init; }
    public string CronExpression { get; init; }
    public string State { get; set; }
    public Datetime NextFireTime { get; set; }
    public Datetime PreviousFireTime { get; set; }
    public Datetime StartTime { get; init; }
    public int TimesTriggered { get; set; }
    public bool Aborted { get; set; }
    public ID OwnerId { get; init; }
}

public static partial class AsyncRuntime
{
    private static readonly Queue<QueuedJob> Jobs = new();
    private static readonly List<TrackedAsyncJob> History = new();
    private static readonly List<TrackedCronTrigger> CronTriggers = new();
    private static int jobCount;
    private static int cronCount;
    private static bool draining;
    private static int batchDepth;
    private static int futureDepth;
    private static int queueableDepth;
    private static int scheduledDepth;

    public static bool IsBatch => batchDepth > 0;
    public static bool IsFuture => futureDepth > 0;
    public static bool IsQueueable => queueableDepth > 0;
    public static bool IsScheduled => scheduledDepth > 0;
    public static IReadOnlyList<TrackedAsyncJob> TrackedJobs => History;
    public static IReadOnlyList<TrackedCronTrigger> TrackedCronTriggers => CronTriggers;

    public static void Reset()
    {
        Jobs.Clear();
        History.Clear();
        CronTriggers.Clear();
        jobCount = 0;
        cronCount = 0;
        draining = false;
        batchDepth = 0;
        futureDepth = 0;
        queueableDepth = 0;
        scheduledDepth = 0;
    }

    public static void Run(AsyncJobKind kind, Action action)
    {
        Enter(kind);
        try
        {
            Limits.Isolate(action);
        }
        finally
        {
            Exit(kind);
        }
    }

    public static void Enqueue(Action job) => Enqueue(null, job);

    public static void Enqueue(ID jobId, Action job)
    {
        Jobs.Enqueue(new QueuedJob { Id = jobId, Action = job });
        if (!Test.Running)
        {
            Drain();
        }
    }

    internal static bool Draining => draining;

    public static void Drain()
    {
        if (draining)
        {
            return;
        }

        draining = true;
        try
        {
            var guard = 0;
            while (Jobs.Count > 0)
            {
                if (++guard > 100)
                {
                    throw new LimitException("Too many asynchronous jobs");
                }

                var queued = Jobs.Dequeue();
                if (IsAborted(queued.Id))
                {
                    continue;
                }

                Mark(queued.Id, "Processing");
                try
                {
                    queued.Action();
                    Mark(queued.Id, "Completed");
                }
                catch (Exception ex)
                {
                    Mark(queued.Id, "Failed", ex.Message);
                    throw;
                }
            }
        }
        finally
        {
            draining = false;
        }
    }

    public static ID NextJobId()
    {
        jobCount++;
        return ID.valueOf("707" + jobCount.ToString("000000000000"));
    }

    // AsyncApexJob rows point at the top-level class.
    internal static string JobClassName(object job)
    {
        var type = job?.GetType();
        while (type?.DeclaringType != null) type = type.DeclaringType;
        return type?.Name;
    }

    public static ID BeginJob(AsyncJobKind kind, string className, string methodName, ID cronTriggerId = null)
    {
        var jobId = NextJobId();
        History.Add(new TrackedAsyncJob
        {
            Id = jobId,
            JobType = JobTypeName(kind),
            ClassName = className,
            MethodName = methodName,
            Status = "Queued",
            CronTriggerId = cronTriggerId,
            CreatedDate = Datetime.now(),
            TotalJobItems = kind == AsyncJobKind.Batch ? 1 : 0
        });
        return jobId;
    }

    public static ID BeginScheduled(string className, string jobName, string cronExpression)
    {
        cronCount++;
        var detailId = ID.valueOf("08a" + cronCount.ToString("000000000000"));
        var triggerId = ID.valueOf("08e" + cronCount.ToString("000000000000"));
        var jobId = BeginJob(AsyncJobKind.Scheduled, className, "execute", triggerId);
        CronTriggers.Add(new TrackedCronTrigger
        {
            Id = triggerId,
            CronJobDetailId = detailId,
            AsyncJobId = jobId,
            JobName = jobName,
            CronExpression = cronExpression,
            State = "WAITING",
            NextFireTime = CronNextFire.After(cronExpression, Datetime.now()) ?? Datetime.now().addDays(1),
            StartTime = Datetime.now(),
            OwnerId = UserInfo.getUserId(),
            TimesTriggered = 0
        });
        return triggerId;
    }

    public static void Abort(ID jobId)
    {
        if (jobId == null)
        {
            return;
        }

        TrackedCronTrigger matchedTrigger = null;
        foreach (var trigger in CronTriggers)
        {
            if (trigger.Id == jobId)
            {
                matchedTrigger = trigger;
                break;
            }
        }

        if (matchedTrigger != null)
        {
            if (matchedTrigger.Aborted) throw new StringException("Job does not exist or is already aborted.");
            matchedTrigger.Aborted = true;
            matchedTrigger.NextFireTime = null;
            AbortJob(matchedTrigger.AsyncJobId);
            return;
        }

        foreach (var job in History)
        {
            if (job.Id != jobId)
            {
                continue;
            }

            if (string.Equals(job.JobType, "ScheduledApex", StringComparison.OrdinalIgnoreCase) && job.CronTriggerId != null)
            {
                throw new StringException("You can't abort scheduled apex jobs by calling system.abortjob with an AsyncApexJob ID. You must call system.abortjob with the parent CronTrigger ID.");
            }

            AbortJob(job.Id);
            return;
        }

        if (jobId.to15().StartsWith("707") || jobId.to15().StartsWith("08e")) throw new StringException("Job does not exist or is already aborted.");
    }

    private static void AbortJob(ID jobId)
    {
        foreach (var job in History)
        {
            if (job.Id != jobId)
            {
                continue;
            }

            job.Status = "Aborted";
            job.CompletedDate = Datetime.now();
            return;
        }
    }

    private static bool IsAborted(ID jobId)
    {
        if (jobId == null)
        {
            return false;
        }

        foreach (var job in History)
        {
            if (job.Id == jobId)
            {
                return string.Equals(job.Status, "Aborted", StringComparison.OrdinalIgnoreCase);
            }
        }

        return false;
    }

    public static ID CronTriggerIdForJob(ID jobId)
    {
        foreach (var trigger in CronTriggers)
        {
            if (trigger.AsyncJobId == jobId)
            {
                return trigger.Id;
            }
        }

        return null;
    }

    // Batches started from a QueryLocator get a child BatchApexWorker job.
    internal static void AddWorker(ID jobId)
    {
        foreach (var job in History) if (job.Id == jobId) job.WorkerId = NextJobId();
    }

    // finish() already sees the job's CompletedDate.
    internal static void StampCompletion(ID jobId)
    {
        foreach (var job in History) if (job.Id == jobId) job.CompletedDate = Datetime.now();
    }

    private static void Mark(ID jobId, string status, string error = null)
    {
        if (jobId == null)
        {
            return;
        }

        foreach (var job in History)
        {
            if (job.Id != jobId)
            {
                continue;
            }

            // A scheduled job that aborts itself stays aborted.
            if (job.CronTriggerId != null && job.Status == "Aborted") return;
            job.Status = status;
            if (status == "Completed" || status == "Failed")
            {
                job.CompletedDate ??= Datetime.now();
                job.JobItemsProcessed = status == "Completed" ? (job.TotalJobItems > 0 ? job.TotalJobItems : 1) : job.JobItemsProcessed;
                job.NumberOfErrors = status == "Failed" ? 1 : 0;
                job.ExtendedStatus = error;
            }

            if (job.CronTriggerId == null)
            {
                return;
            }

            foreach (var trigger in CronTriggers)
            {
                if (trigger.Id != job.CronTriggerId)
                {
                    continue;
                }

                if (status == "Processing")
                {
                    trigger.State = "EXECUTING";
                }
                else if (status == "Completed")
                {
                    // Test.stopTest() runs the job without advancing its CronTrigger.
                    trigger.State = "WAITING";
                }
                else if (status == "Failed")
                {
                    trigger.State = "ERROR";
                    trigger.PreviousFireTime = Datetime.now();
                }
            }

            return;
        }
    }

    private static string JobTypeName(AsyncJobKind kind) => kind switch
    {
        AsyncJobKind.Batch => "BatchApex",
        AsyncJobKind.Future => "Future",
        AsyncJobKind.Queueable => "Queueable",
        AsyncJobKind.Scheduled => "ScheduledApex",
        _ => kind.ToString()
    };

    private sealed class QueuedJob
    {
        public ID Id { get; init; }
        public Action Action { get; init; }
    }

    private static void Enter(AsyncJobKind kind)
    {
        switch (kind)
        {
            case AsyncJobKind.Batch:
                batchDepth++;
                break;
            case AsyncJobKind.Future:
                futureDepth++;
                break;
            case AsyncJobKind.Queueable:
                queueableDepth++;
                break;
            case AsyncJobKind.Scheduled:
                scheduledDepth++;
                break;
        }
    }

    private static void Exit(AsyncJobKind kind)
    {
        switch (kind)
        {
            case AsyncJobKind.Batch:
                if (batchDepth > 0) batchDepth--;
                break;
            case AsyncJobKind.Future:
                if (futureDepth > 0) futureDepth--;
                break;
            case AsyncJobKind.Queueable:
                if (queueableDepth > 0) queueableDepth--;
                break;
            case AsyncJobKind.Scheduled:
                if (scheduledDepth > 0) scheduledDepth--;
                break;
        }
    }
}

internal sealed class JobContext : QueueableContext, BatchableContext, Database.BatchableContext, SchedulableContext
{
    private readonly ID id;
    private readonly ID triggerId;
    public JobContext(ID id, ID triggerId = null)
    {
        this.id = id;
        this.triggerId = triggerId ?? id;
    }
    public ID getJobId() => id;
    public ID getChildJobId() => id;
    public ID getTriggerId() => triggerId;
}
