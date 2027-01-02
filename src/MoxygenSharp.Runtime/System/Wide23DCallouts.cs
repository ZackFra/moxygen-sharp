using System.Runtime.CompilerServices;

namespace Apex.System;

// Callout, HTTP and REST behavior observed on a Salesforce org.
public partial class Database
{
    private static readonly ConditionalWeakTable<Savepoint, StrongBox<bool>> PendingAt = new();

    // An open savepoint blocks callouts by itself; work done after it is undone by a rollback.
    private static Savepoint OpenSavepoint()
    {
        var before = Limits.HasPendingWork;
        var savepoint = Track(EventBusRuntime.Savepoint());
        Limits.SetPendingWork(before);
        PendingAt.AddOrUpdate(savepoint, new StrongBox<bool>(before));
        return savepoint;
    }

    private static void UndoTo(Savepoint savepoint)
    {
        Unwind(savepoint, false);
        EventBusRuntime.Rollback(savepoint);
        AsyncRuntime.RollbackTo(savepoint);
        if (PendingAt.TryGetValue(savepoint, out var before)) Limits.SetPendingWork(before.Value);
    }
}

public static partial class Limits
{
    internal static void SetPendingWork(bool pending) => pendingWork = pending;
}

public partial class Http
{
    public override string ToString() => "System.Http[]";
}

public partial class HttpRequest
{
    private const string TokenMarks = "!#$%&'*+-.^_`|~";
    private Dom.Document document;

    internal Dom.Document Document => document;

    internal void SetDocument(Dom.Document doc)
    {
        Wide9MCompat.Arg(doc, 1);
        if (body != null) throw new CalloutException("HTTP body already defined");
        document = doc;
    }

    private void CheckNoDocument()
    {
        if (document != null) throw new CalloutException("HTTP XML body already defined");
    }

    private static string HeaderName(string key)
    {
        Wide9MCompat.Arg(key, 1);
        if (key.Length == 0 || !key.All(c => char.IsAsciiLetterOrDigit(c) || TokenMarks.Contains(c)))
            throw new CalloutException("Attempt to use invalid header in request");
        return key;
    }

    public void setTimeout(int? value) => setTimeout(value ?? throw new NullPointerException("Argument 1 cannot be null"));
    public void setCompressed(bool? value) => setCompressed(value ?? throw new NullPointerException("Argument 1 cannot be null"));
}

public partial class HttpResponse
{
    public void setStatusCode(int? value) => setStatusCode(value ?? throw new NullPointerException("Argument 1 cannot be null"));

    internal string XmlBody() => string.IsNullOrEmpty(body) ? throw new XmlException("No body found in HTTP response") : body;

    internal Dom.Document XmlDocument()
    {
        var doc = new Dom.Document();
        var text = XmlBody();
        try { doc.load(text); }
        catch (XmlException e) when (e.getMessage().StartsWith("Failed to parse XML due to: ", StringComparison.Ordinal))
        {
            throw new XmlException(e.getMessage()["Failed to parse XML due to: ".Length..]);
        }
        return doc;
    }
}

public abstract partial class StaticResourceMockBase
{
    public void setStatusCode(int? httpStatusCode) => setStatusCode(httpStatusCode ?? throw new NullPointerException("Argument 1 cannot be null"));
}

public static partial class Limits
{
    // Apex cannot catch a LimitException; local coverage tests observe one through this hook.
    public static string moxygenLimitFailure(Callable work)
    {
        try { work.call("run", new Map<string, object>()); }
        catch (LimitException e) { return e.getMessage(); }
        return null;
    }
}
