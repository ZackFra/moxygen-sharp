using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Apex.System;

public class HttpRequest
{
    private readonly Map<string, string> headers = new();
    public string method { get; set; } = "GET";
    public string endpoint { get; set; }
    public string body { get; set; }
    public int timeout { get; set; } = 10000;
    public bool compressed { get; set; }

    public void setMethod(string value) => method = value;
    public string getMethod() => method;
    public void setEndpoint(string value) => endpoint = value;
    public string getEndpoint() => endpoint;
    public void setBody(string value) => body = value;
    public string getBody() => body;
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


public static class AsyncRuntime
{
    private static readonly Queue<Action> Jobs = new();
    private static int jobCount;
    private static bool draining;

    public static void Reset()
    {
        Jobs.Clear();
        jobCount = 0;
        draining = false;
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
}

internal sealed class JobContext : QueueableContext, BatchableContext, Database.BatchableContext, SchedulableContext
{
    private readonly ID id;
    public JobContext(ID id) { this.id = id; }
    public ID getJobId() => id;
    public ID getChildJobId() => id;
    public ID getTriggerId() => id;
}
