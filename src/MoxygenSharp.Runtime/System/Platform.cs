namespace Apex.System;

public static partial class Limits
{
    private static int queries;
    private static int dmlStatements;
    private static int queryRows;

    public static int getQueries() => queries;
    public static int getLimitQueries() => IsAsync && !CorpusApiRuntime.InFinalizer ? 200 : 100;
    public static int getDmlStatements() => dmlStatements;
    public static int getLimitDmlStatements() => 150;
    public static int getQueryRows() => queryRows;
    public static int getLimitQueryRows() => 50000;
    public static int getDmlRows() => dmlRows;
    public static int getLimitDmlRows() => 10000;
    public static int getCpuTime() => 0;
    public static int getLimitCpuTime() => IsAsync && !CorpusApiRuntime.InFinalizer ? 60000 : 10000;
    public static int getHeapSize() => HeapEstimate();
    public static int getLimitHeapSize() => IsAsync ? 25000000 : 10000000;
    public static int getCallouts() => callouts;
    public static int getLimitCallouts() => Wide15CCompat.CalloutLimit;
    public static int getFutureCalls() => futureCalls;
    public static int getLimitFutureCalls() => AsyncRuntime.IsBatch ? 0 : CorpusApiRuntime.InFinalizer ? 1 : 50;
    public static int getQueueableJobs() => queueableJobs;
    public static int getLimitQueueableJobs() => IsAsync ? 1 : 50;
    public static int getAsyncCalls() => asyncCalls;
    public static int getLimitAsyncCalls() => AsyncCallLimit;
    public static int getSoslQueries() => soslQueries;
    public static int getLimitSoslQueries() => 20;
    public static int getEmailInvocations() => emailInvocations;
    public static int getLimitEmailInvocations() => 10;

    private static int dmlRows;
    private static int callouts;
    private static int futureCalls;
    private static int queueableJobs;
    private static int asyncCalls;
    private static int soslQueries;
    private static int emailInvocations;

    public static void recordQuery(int rows)
    {
        queries++;
        queryRows += rows;
        enforce(queries, getLimitQueries(), "Too many SOQL queries: " + queries);
        enforce(queryRows, getLimitQueryRows(), "Too many query rows: " + queryRows);
    }

    public static void recordDml() => recordDml(0);
    internal static void AddDmlRows(int rows) => dmlRows += rows;

    public static void recordDml(int rows)
    {
        if (Fold()) return;
        dmlStatements++;
        if (rows > 0) pendingWork = true;
        dmlRows += rows;
        enforce(dmlStatements, getLimitDmlStatements(), "Too many DML statements: " + dmlStatements);
        enforce(dmlRows, getLimitDmlRows(), "Too many DML rows: " + dmlRows);
    }

    public static void recordCallout()
    {
        callouts++;
        enforce(callouts, getLimitCallouts(), "Too many callouts: " + callouts);
    }

    public static void recordQueueable() => queueableJobs++;

    public static void recordFuture() => CountFuture();

    public static void reset()
    {
        queries = 0;
        dmlStatements = 0;
        queryRows = 0;
        dmlRows = 0;
        callouts = 0;
        futureCalls = 0;
        ForgetEnqueued();
        queueableJobs = 0;
        asyncCalls = 0;
        soslQueries = 0;
        emailInvocations = 0;
        ResetExtra();
        ResetExtended();
        ResetHeap();
    }

    public static void recordSosl()
    {
        soslQueries++;
        enforce(soslQueries, getLimitSoslQueries(), "Too many SOSL queries: " + soslQueries);
    }

    public static void recordEmailInvocation()
    {
        emailInvocations++;
        enforce(emailInvocations, getLimitEmailInvocations(), "Too many Email Invocations: " + emailInvocations);
    }

    public static void resetEmailInvocations() => emailInvocations = 0;

    private static void enforce(int used, int limit, string message)
    {
        if (used > limit)
        {
            throw new LimitException(message);
        }
    }
}

public class Savepoint
{
    public object State { get; set; }
}

public enum TriggerOperation
{
    BEFORE_INSERT, AFTER_INSERT, BEFORE_UPDATE, AFTER_UPDATE, BEFORE_DELETE, AFTER_DELETE, AFTER_UNDELETE
}

public static class Trigger
{
    public static bool isExecuting => TriggerDispatcher.Current != null;
    public static TriggerOperation? operationType => TriggerDispatcher.Current == null
        ? null
        : TriggerDispatcher.Current.IsInsert && TriggerDispatcher.Current.IsBefore ? TriggerOperation.BEFORE_INSERT
        : TriggerDispatcher.Current.IsInsert ? TriggerOperation.AFTER_INSERT
        : TriggerDispatcher.Current.IsUpdate && TriggerDispatcher.Current.IsBefore ? TriggerOperation.BEFORE_UPDATE
        : TriggerDispatcher.Current.IsUpdate ? TriggerOperation.AFTER_UPDATE
        : TriggerDispatcher.Current.IsDelete && TriggerDispatcher.Current.IsBefore ? TriggerOperation.BEFORE_DELETE
        : TriggerDispatcher.Current.IsDelete ? TriggerOperation.AFTER_DELETE
        : TriggerOperation.AFTER_UNDELETE;
    // Outside a trigger, Apex reports no operation.
    public static TriggerOperation? UserOperationType => TriggerDispatcher.Current == null ? null : operationType;
    public static bool isBefore => TriggerDispatcher.Current?.IsBefore ?? false;
    public static bool isAfter => TriggerDispatcher.Current?.IsAfter ?? false;
    public static bool isInsert => TriggerDispatcher.Current?.IsInsert ?? false;
    public static bool isUpdate => TriggerDispatcher.Current?.IsUpdate ?? false;
    public static bool isDelete => TriggerDispatcher.Current?.IsDelete ?? false;
    public static bool isUndelete => TriggerDispatcher.Current?.IsUndelete ?? false;
    public static dynamic @new => TriggerDispatcher.Current?.NewRecords;
    public static dynamic old => TriggerDispatcher.Current?.OldRecords;
    public static dynamic newMap => TriggerDispatcher.Current?.NewMap;
    public static dynamic oldMap => TriggerDispatcher.Current?.OldMap;
    public static int size => TriggerDispatcher.Current?.NewRecords?.size()
        ?? TriggerDispatcher.Current?.OldRecords?.size()
        ?? 0;
}

public partial class Blob
{
    private readonly byte[] data;
    public Blob(byte[] data) { this.data = data ?? Array.Empty<byte>(); }
    [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)] public static Blob valueOf(string value) => new(global::System.Text.Encoding.UTF8.GetBytes(Wide9MCompat.Required(value)));
    public static Blob valueOf(byte[] value) => new(value);
    public byte[] bytes() => data;
    public int size() => data.Length;
    public override bool Equals(object obj) => obj is Blob other && data.AsSpan().SequenceEqual(other.data);
    public override int GetHashCode() { var h = 1; foreach (var b in data) h = unchecked(31 * h + (sbyte)b); return h; }
    public override string ToString() => Shown;
    public string toString()
    {
        try { return StrictUtf8.GetString(data); }
        catch (DecoderFallbackException) { throw new StringException("BLOB is not a valid UTF-8 string"); }
    }
}

public static class EncodingUtil
{
    public static string base64Encode(Blob input) => Convert.ToBase64String(Wide9MCompat.Required(input).bytes());
    public static Blob base64Decode(string input)
    {
        var text = string.Concat(Wide9MCompat.Required(input).Where(c => !char.IsWhiteSpace(c)));
        // Apex ignores padding wherever it appears, accepts unpadded input and drops a dangling final character.
        text = text.Replace("=", "");
        foreach (var c in text)
            if (!(char.IsAsciiLetterOrDigit(c) || c is '+' or '/')) throw new StringException("Unrecognized base64 character: " + c);
        if (text.Length % 4 != 0)
            text = text.Length % 4 == 1 ? text.Substring(0, text.Length - 1) : text.PadRight(text.Length + 4 - text.Length % 4, '=');
        return new(Convert.FromBase64String(text));
    }
    public static string urlEncode(string input, string encoding) => UrlCodec.Encode(input, encoding);
    public static string urlDecode(string input, string encoding) => UrlCodec.Decode(input, encoding);
    public static string convertToHex(Blob input) => Convert.ToHexString(Wide9MCompat.Required(input).bytes()).ToLowerInvariant();
    public static Blob convertFromHex(string input) => Blob.valueOf(OrgCCompat.FromHex(Wide9MCompat.Required(input)));

}
