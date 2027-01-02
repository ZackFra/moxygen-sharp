namespace Apex.System;

internal static class Wide11CCompat
{
    private static readonly Dictionary<string, (DescribeSObjectResult Describe, DescribeFieldResult[] Fields)> Defaulted = new(StringComparer.OrdinalIgnoreCase);

    // Deploying a custom metadata record fills the fields it leaves out with their defaults.
    internal static void FillMetadataDefaults(SObject row)
    {
        var describe = row.ApiName == null ? null : SchemaCatalog.GetType(row.ApiName)?.getDescribe();
        if (describe == null) return;
        if (!Defaulted.TryGetValue(row.ApiName, out var cached) || !ReferenceEquals(cached.Describe, describe))
        {
            cached = (describe, describe.fields.getMap().Values.Select(t => t.getDescribe())
                .Where(f => f.Metadata != null && !f.isCalculated() && f.getType() != DisplayType.REFERENCE
                    && f.getName().EndsWith("__c", StringComparison.OrdinalIgnoreCase)
                    && (f.ComputedDefault() != null || f.LiteralDefault() is { } v && v is not false))
                .ToArray());
            Defaulted[row.ApiName] = cached;
        }

        foreach (var field in cached.Fields)
        {
            if (row.isSet(field.getName())) continue;
            object value;
            try { value = FieldDefaults.Evaluate(field, row); }
            catch (global::System.Exception) { continue; }
            // A literal percent default is read as a fraction.
            if (value is decimal fraction && field.getType() == DisplayType.PERCENT && field.ComputedDefault() == null) value = fraction * 100;
            if (value != null) row.put(field.getName(), value);
        }
    }
}

public static partial class AsyncRuntime
{
    // A future called by a queueable, finalizer or scheduled job that Test.stopTest() is running stays queued.
    private static bool HoldsFuture(ID jobId) =>
        draining && Test.Running && (IsQueueable || IsScheduled) && jobId != null
        && History.Count > 0 && History[^1].Id == jobId && History[^1].JobType == "Future";
}

public static class Wide11CClock
{
    private static readonly long[] Recent = new long[64];
    private static int next;

    public static Datetime Now()
    {
        var ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        Recent[next++ & 63] = ms;
        return Datetime.newInstance(ms);
    }

    internal static bool Issued(long ms) => Array.IndexOf(Recent, ms) >= 0;
}

public partial class SObject
{
    // The database keeps datetimes to the second.
    internal void DropMilliseconds()
    {
        List<(string, Datetime)> changes = null;
        foreach (var pair in fields)
        {
            if (pair.Value is not Datetime stamp) continue;
            if (stamp.WholeSecond() is var whole && !ReferenceEquals(whole, stamp)) (changes ??= new()).Add((pair.Key, whole));
        }
        if (changes != null) foreach (var (k, v) in changes) fields[k] = v;
    }
}

public sealed partial class Datetime
{
    internal Datetime WholeSecond()
    {
        var extra = value.Ticks % TimeSpan.TicksPerSecond;
        return extra == 0 ? this : With(value.AddTicks(-extra));
    }

    // equals() and the equality assertions compare datetimes to the second.
    internal bool SameSecond(Datetime other) =>
        other is not null && shift == other.shift && value.Ticks / TimeSpan.TicksPerSecond == other.value.Ticks / TimeSpan.TicksPerSecond;

    public bool equals(object other) => ApexBoxing.Unbox(other) is Datetime d && SameSecond(d);
}
