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

public class HttpRequest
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

    public void setMethod(string value) => method = value;
    public string getMethod() => method;
    public void setEndpoint(string value) => endpointValue = value;
    public string getEndpoint() => NamedCredentials.Resolve(endpointValue);
    public void setBody(string value) => body = value;
    public string getBody() => body;
    public void setBodyAsBlob(Blob value) => body = value?.toString();
    public Blob getBodyAsBlob() => Blob.valueOf(body);
    public void setTimeout(int value) => timeout = value;
    public int getTimeout() => timeout;
    public void setCompressed(bool value) => compressed = value;
    public void setHeader(string key, string value) => headers.put(key, value);
    public string getHeader(string key) => headers.get(key);
    public List<string> getHeaderKeys()
    {
        var keys = new List<string>();
        foreach (var key in headers.keySet())
        {
            keys.add(key);
        }

        return keys;
    }
}

public class HttpResponse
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
    public string getBody() => body;
    public Blob getBodyAsBlob() => Blob.valueOf(body);
    public void setHeader(string key, string value) => headers.put(key, value);
    public string getHeader(string key) => headers.get(key);
    public List<string> getHeaderKeys()
    {
        var keys = new List<string>();
        foreach (var key in headers.keySet())
        {
            keys.add(key);
        }

        return keys;
    }
}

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

        if (request != null)
        {
            request.setEndpoint(NamedCredentials.Resolve(request.getEndpoint()));
        }

        Limits.recordCallout();
        return mock.respond(request);
    }
}

public static class Crypto
{
    public static Blob generateDigest(string algorithm, Blob input)
    {
        var bytes = input == null ? Array.Empty<byte>() : global::System.Text.Encoding.UTF8.GetBytes(input.ToString());
        var hash = (algorithm ?? "SHA-256").Replace("-", string.Empty).ToUpperInvariant() switch
        {
            "MD5" => MD5.HashData(bytes),
            "SHA1" or "SHA" => SHA1.HashData(bytes),
            "SHA256" => SHA256.HashData(bytes),
            "SHA512" => SHA512.HashData(bytes),
            _ => throw new SecurityException("Unsupported digest algorithm: " + algorithm)
        };
        return Blob.valueOf(hash);
    }

    public static int getRandomInteger() => RandomNumberGenerator.GetInt32(int.MinValue, int.MaxValue);
    public static long getRandomLong() => BitConverter.ToInt64(RandomNumberGenerator.GetBytes(8));

    public static Blob generateAesKey(int size)
    {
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

public static class AsyncRuntime
{
    private static readonly Queue<Action> Jobs = new();
    private static int jobCount;
    private static bool draining;
    private static int batchDepth;
    private static int futureDepth;
    private static int queueableDepth;
    private static int scheduledDepth;

    public static bool IsBatch => batchDepth > 0;
    public static bool IsFuture => futureDepth > 0;
    public static bool IsQueueable => queueableDepth > 0;
    public static bool IsScheduled => scheduledDepth > 0;

    public static void Reset()
    {
        Jobs.Clear();
        jobCount = 0;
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
            action();
        }
        finally
        {
            Exit(kind);
        }
    }

    public static void Enqueue(Action job)
    {
        Jobs.Enqueue(job);
        if (!Test.Running)
        {
            Drain();
        }
    }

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

                Jobs.Dequeue()();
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
    public JobContext(ID id) { this.id = id; }
    public ID getJobId() => id;
    public ID getChildJobId() => id;
    public ID getTriggerId() => id;
}
