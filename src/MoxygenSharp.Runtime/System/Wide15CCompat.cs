using System.Reflection;
using ClrType = System.Type;

namespace Apex.System;

internal static class Wide15CCompat
{
    // ---------- Callouts from asynchronous jobs ----------

    private enum Gate { Open, Refused, Exhausted }
    private static Gate gate;


    private static void Within(Gate next, Action body)
    {
        var outer = gate;
        gate = next;
        try { body(); }
        finally { gate = outer; }
    }

    internal static void RunFuture(bool callout, Action body) => Within(callout ? Gate.Open : Gate.Refused, body);
    internal static void RunQueueable(object job, Action body) => Within(job is Database.AllowsCallouts ? Gate.Open : Gate.Refused, body);
    internal static void RunBatch(object batch, Action body) => Within(batch is Database.AllowsCallouts ? Gate.Open : Gate.Exhausted, body);

    // Queueables report no callouts left but refuse them with the future method message.
    internal static int CalloutLimit => gate == Gate.Exhausted || gate == Gate.Refused && AsyncRuntime.IsQueueable ? 0 : 100;

    internal static void CheckCallout(object mock)
    {
        if (gate == Gate.Refused)
            throw new CalloutException("Callout not allowed from this future method. Please enable callout by annotating the future method. eg: @Future(callout=true)");
        if (mock == null) throw new TypeException("Methods defined as TestMethod do not support Web service callouts");
    }

    internal static HttpResponse Send(HttpRequest request)
    {
        var mock = Test.CalloutMock;
        CheckCallout(mock);
        if (request == null) throw new NullPointerException("Argument 1 cannot be null");
        CalloutGuard.Check();
        Limits.recordCallout();
        return mock.respond(request) ?? throw new UnexpectedException("Cannot invoke \"common.apex.api.net.HttpResponse.toString()\" because \"response\" is null");
    }

    internal static void SetMock(ClrType type, object mock)
    {
        if (type == null) throw new NullPointerException("Null type token");
        if (!type.IsInterface) throw new TypeException("Supplied type is not an interface");
        var http = typeof(HttpCalloutMock).IsAssignableFrom(type);
        var soap = typeof(WebServiceMock).IsAssignableFrom(type);
        if (mock != null && (http ? mock is not HttpCalloutMock : soap ? mock is not WebServiceMock : !type.IsInstanceOfType(mock)))
            throw new TypeException("Mock object doesn't implement the supplied interface");
        if (http) Test.CalloutMock = (HttpCalloutMock)mock;
        if (soap) Test.SoapMock = (WebServiceMock)mock;
    }

    // ---------- Continuation ----------

    internal static object InvokeContinuation(object controller, Continuation continuation)
    {
        if (controller == null) throw new NullPointerException("Null controller");
        if (continuation == null) throw new NullPointerException("Null continuation");
        var name = continuation.continuationMethod ?? throw new NullPointerException("Continuation.ContinuationMethod is null");
        var method = controller.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy)
            .FirstOrDefault(m => m.DeclaringType != typeof(object) && m.GetParameters().Length == 0 && string.Equals(m.Name.TrimStart('@'), name, StringComparison.OrdinalIgnoreCase))
            ?? throw new TypeException("No method '" + name + "()' on provided controller type.");
        try { return method.Invoke(method.IsStatic ? null : controller, null); }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }

    // ---------- Stubs ----------

    internal static void CheckStub(ClrType type, StubProvider provider)
    {
        if (type == null) throw new NullPointerException("Attempt to de-reference a null object");
        if (provider == null) throw new NullPointerException("stubProvider cannot be null");
        if (ApexBoxing.Underlying(type) != null || type == typeof(Date) || type == typeof(Datetime) || type == typeof(Time) || type == typeof(ID) || type == typeof(Blob) || typeof(SObject).IsAssignableFrom(type) || type == typeof(string) || type == typeof(object) || type.IsPrimitive || type == typeof(decimal) || type.IsGenericType && type.Assembly == typeof(Wide15CCompat).Assembly)
            throw new TypeException("Test.createStub() can only be invoked on user defined types.");
        if (type.Assembly == typeof(Wide15CCompat).Assembly || typeof(SObject).IsAssignableFrom(type))
            throw new TypeException("Test.createStub() can only be called with classes in the current namespace");
        if (type.IsNested) throw new TypeException("Test.createStub() cannot be called with inner Apex classes");
    }

    internal static object StubResult(object value, ClrType target)
    {
        if (value == null || target == typeof(void) || target.IsInstanceOfType(value)) return ClassStubs.Convert(value, target);
        var plain = ApexBoxing.Unbox(value);
        var wanted = ApexBoxing.Underlying(target) ?? Nullable.GetUnderlyingType(target) ?? target;
        if (wanted == typeof(int) && plain is long or decimal or double)
            throw new TypeException($"Invalid conversion from runtime type {ApexCovariance.Name(plain.GetType())} to Integer");
        if (value is IApexView && wanted.IsGenericType && wanted.GetGenericTypeDefinition() == typeof(List<>))
        {
            if (ApexCovariance.TryConvert(value, target, true, out var fitted)) return fitted;
            if (value.GetType() == typeof(List<object>) && IterableOrigin.Of(value) == value && ApexCovariance.RuntimeName(value) == "List<ANY>")
                throw new TypeException($"Invalid conversion from runtime type List<ANY> to {ApexCovariance.Name(wanted)}");
        }
        return ClassStubs.Convert(value, target);
    }
}

public static partial class Test
{
    public static object invokeContinuationMethod(object controller, Continuation continuation) => Wide15CCompat.InvokeContinuation(controller, continuation);
}

public static partial class AsyncRuntime
{
    private const int ActiveBatches = 5;

    public static void RunFuture(bool callout, Action body) => Run(AsyncJobKind.Future, () => Wide15CCompat.RunFuture(callout, body));

    // Test.stopTest() runs futures first, then queueables, batches and scheduled jobs.
    internal static void OrderForTest()
    {
        if (Jobs.Count < 2) return;
        var ordered = Jobs.OrderBy(j => (j.Id == null ? null : Find(j.Id)?.JobType) switch
        {
            "Future" => 0, "Queueable" => 1, "BatchApex" => 2, "ScheduledApex" => 3, _ => 2
        }).ToArray();
        Jobs.Clear();
        foreach (var job in ordered) Jobs.Enqueue(job);
    }

    // Batches beyond the five that may run at once wait in the flex queue.
    internal static void HoldOverflow(ID jobId)
    {
        if (!Test.Running) return;
        var active = History.Count(j => j.JobType == "BatchApex" && j.Status == "Queued" && j.Id != jobId);
        if (active < ActiveBatches) return;
        Find(jobId).Status = "Holding";
        FlexQueue.Order.Add(jobId);
    }

    internal static void EnqueueTestBatches(int count)
    {
        if (count < 1) throw new InvalidParameterValueException("Number of Jobs must not be null or less than 1");
        for (var i = 0; i < count && FlexQueue.Order.Count < 100; i++)
        {
            var id = BeginJob(AsyncJobKind.Batch, null, null);
            // In a test only the first of these jobs starts at once.
            if (History.Any(j => j.JobType == "BatchApex" && j.Status == "Queued" && j.Id != id)) { Find(id).Status = "Holding"; FlexQueue.Order.Add(id); }
            Enqueue(id, () => { });
        }
    }
}
