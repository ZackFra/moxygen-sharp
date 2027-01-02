using global::System.Globalization;

namespace Apex.System;

// Platform API behavior checked against a Salesforce org.
internal static class Wide9MCompat
{
    internal static T Arg<T>(T value, int position) where T : class =>
        value ?? throw new NullPointerException("Argument " + position + " cannot be null");

    internal static T Required<T>(T value) where T : class =>
        value ?? throw new NullPointerException("Argument cannot be null.");

    internal static string Message(string message) => message ?? throw new NullPointerException("Message parameter cannot be null");

    // Assertions compare strings case-sensitively.
    internal static bool Same(object expected, object actual) =>
        expected is string a && actual is string b ? string.Equals(a, b, StringComparison.Ordinal)
        : expected is Datetime x && actual is Datetime y ? x.SameSecond(y) : ApexStdlib.Eq(expected, actual);

    internal static string Text(object value)
    {
        if (value == null) return "null";
        try { return ApexText.ValueOf(value) ?? "null"; }
        catch (global::System.Exception) { return value.GetType().Name; }
    }

    internal static AssertException Failed(string detail = null) =>
        new(detail == null ? "Assertion Failed" : "Assertion Failed: " + detail);

    internal static AssertException Suffixed(string detail, string message) => Failed(message == null ? detail : detail + ": " + message);

    internal static AssertException Prefixed(string detail, string message) => Failed(message == null ? detail : message + ": " + detail);

    internal static void Check(bool ok, string detail, string message)
    {
        if (!ok) throw Suffixed(detail, message);
    }

    internal static void Equal(object expected, object actual, string message)
    {
        if (!Same(expected, actual)) throw AssertException.Mismatch(message, expected, actual);
    }

    internal static void NotEqual(object expected, object actual, string message)
    {
        if (Same(expected, actual)) throw Prefixed("Same value: " + Text(expected), message);
    }

    private static int LongHash(long v) => unchecked((int)(v ^ (long)((ulong)v >> 32)));

    internal static int Hash(object value) => value switch
    {
        bool b => b ? 1231 : 1237,
        double d => LongHash(BitConverter.DoubleToInt64Bits(d)),
        decimal m => LongHash(BitConverter.DoubleToInt64Bits(double.Parse(m.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture))),
        Date day => LongHash((day.toDateTime().Date.Ticks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerMillisecond),
        ID id => Apex.ApexSharp.Extensions.StringExtensions.hashCode(((string)id).ToUpperInvariant()),
        string text => Apex.ApexSharp.Extensions.StringExtensions.hashCode(text),
        IApexCollection collection => collection.hashCode(),
        SObject record => record.ContentHash(),
        _ => ApexValues.SystemHash(value)
    };

    private const string JobIds = "Only CronTrigger IDs and batch, future, and queueable job IDs are supported.";

    internal static ID JobId(string text)
    {
        if (!text.StartsWith("707", StringComparison.Ordinal) && !text.StartsWith("08e", StringComparison.Ordinal)) throw new StringException(JobIds);
        try { return ID.valueOf(text); }
        catch (StringException) { throw new StringException("Invalid parameter value \"" + text + "\" for parameter \"id\"."); }
    }

    internal static void Abort(string text)
    {
        if (text == null) throw new StringException("jobId expression cannot be 'null'");
        Limits.RecordAbort();
        AsyncRuntime.Abort(JobId(text));
    }

    internal static PageReference Redirect(string url) => new PageReference(url).setRedirect(true);
}

public partial class Database
{
    private static readonly global::System.Collections.Generic.List<Savepoint> UserSavepoints = new();

    private static Savepoint Track(Savepoint savepoint)
    {
        UserSavepoints.Add(savepoint);
        AsyncRuntime.MarkSavepoint(savepoint);
        return savepoint;
    }

    // Drops the savepoints taken after this one, and this one too when released.
    private static void Unwind(Savepoint savepoint, bool release)
    {
        Wide9MCompat.Arg(savepoint, 1);
        var at = UserSavepoints.IndexOf(savepoint);
        if (at < 0) { if (!release) Limits.recordDml(0); throw new TypeException("Savepoint does not exist in this context"); }
        if (!release) at++;
        UserSavepoints.RemoveRange(at, UserSavepoints.Count - at);
    }

    internal static void ForgetSavepoints() => UserSavepoints.Clear();
}

public static partial class Limits
{
    internal static bool InTest => testPhase == 1;
}

public partial class DmlException
{
    private string[] rowTypes;

    internal bool TagRows(List<SObject> records)
    {
        if (rowTypes == null && records != null) rowTypes = records.Select(r => r?.ApiName).ToArray();
        return false;
    }
}

public partial class System
{
    public static bool isFunctionCallback() => false;
}
