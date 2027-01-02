using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class Limits
{
    private static int aggregateQueries;
    private static int queryLocatorRows;
    private static int publishImmediateDml;
    private static int mobilePushApexCalls;
    private static bool pendingWork;
    private static bool inLocator;
    private static int[] beforeTest;

    private static readonly Regex Subquery = new(@"\(\s*select\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TopFrom = new(@"\bfrom\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static bool IsAsync => AsyncRuntime.IsBatch || AsyncRuntime.IsFuture || AsyncRuntime.IsQueueable;

    public static int getAggregateQueries() => aggregateQueries;
    public static int getLimitAggregateQueries() => 300;
    public static int getQueryLocatorRows() => queryLocatorRows;
    public static int getLimitQueryLocatorRows() => AsyncRuntime.IsBatch ? 50000000 : 10000;
    public static int getPublishImmediateDML() => publishImmediateDml;
    public static int getLimitPublishImmediateDML() => 150;
    public static int getMobilePushApexCalls() => mobilePushApexCalls;
    public static int getLimitMobilePushApexCalls() => 10;
    public static int getChildRelationshipsDescribes() => 0;
    public static int getLimitChildRelationshipsDescribes() => 100;
    public static int getFieldSetsDescribes() => 0;
    public static int getLimitFieldSetsDescribes() => 100;
    public static int getPicklistDescribes() => 0;
    public static int getLimitPicklistDescribes() => 100;
    public static int getRecordTypesDescribes() => 0;
    public static int getLimitRecordTypesDescribes() => 100;
    public static int getFindSimilarCalls() => 0;
    public static int getLimitFindSimilarCalls() => 20;

    internal static bool HasPendingWork => pendingWork;
    internal static void MarkPendingWork() => pendingWork = true;

    // Called when @TestSetup finishes: its DML is committed before each test method.
    public static void EndTestSetup() { try { AsyncRuntime.EndSetup(); } finally { pendingWork = false; } }

    private static void ResetExtended()
    {
        aggregateQueries = 0;
        queryLocatorRows = 0;
        publishImmediateDml = 0;
        mobilePushApexCalls = 0;
        pendingWork = false;
        runAsCalls = 0;
    }

    internal static void RecordPublishImmediate()
    {
        publishImmediateDml++;
        enforce(publishImmediateDml, getLimitPublishImmediateDML(), "Too many Publish Immediate DML: " + publishImmediateDml);
    }

    internal static void RecordQuery(string soql, int rows)
    {
        if (inLocator)
        {
            queryLocatorRows += rows;
            enforce(queryLocatorRows, getLimitQueryLocatorRows(), "Too many query locator rows: " + queryLocatorRows);
        }
        else
        {
            recordQuery(rows);
        }

        var children = CountChildSubqueries(soql);
        if (children > 0)
        {
            aggregateQueries += children;
            enforce(aggregateQueries, getLimitAggregateQueries(), "Too many aggregate queries: " + aggregateQueries);
        }
    }

    // Only subqueries in the SELECT list count as aggregate queries.
    private static int CountChildSubqueries(string soql)
    {
        if (soql == null || soql.IndexOf('(') < 0) return 0;
        var masked = DataCompatRuntime.Mask(soql);
        var count = 0;
        var depth = 0;
        for (var i = 0; i < masked.Length; i++)
        {
            var c = masked[i];
            if (c == '(')
            {
                if (depth == 0 && Subquery.Match(masked, i) is { Success: true } m && m.Index == i) count++;
                depth++;
            }
            else if (c == ')') depth--;
            else if (depth == 0 && (c is 'f' or 'F') && (i == 0 || !char.IsLetterOrDigit(masked[i - 1]) && masked[i - 1] != '_')
                && TopFrom.Match(masked, i) is { Success: true } from && from.Index == i) break;
        }

        return count;
    }

    internal static List<SObject> RunLocator(Func<List<SObject>> source)
    {
        var outer = inLocator;
        inLocator = true;
        try { return source(); }
        finally { inLocator = outer; }
    }

    private static int[] Capture() => new[]
    {
        queries, dmlStatements, queryRows, dmlRows, callouts, futureCalls, queueableJobs, asyncCalls, soslQueries,
        emailInvocations, aggregateQueries, queryLocatorRows, publishImmediateDml, mobilePushApexCalls, pendingWork ? 1 : 0,
        cursors, cursorRows, paginationCursors, paginationRows, cursorFetches, EnqueuedJobs, runAsCalls
    };

    private static void Restore(int[] s)
    {
        (queries, dmlStatements, queryRows, dmlRows, callouts) = (s[0], s[1], s[2], s[3], s[4]);
        (futureCalls, queueableJobs, asyncCalls, soslQueries, emailInvocations) = (s[5], s[6], s[7], s[8], s[9]);
        (aggregateQueries, queryLocatorRows, publishImmediateDml, mobilePushApexCalls) = (s[10], s[11], s[12], s[13]);
        pendingWork = s[14] == 1;
        (cursors, cursorRows, paginationCursors, paginationRows, cursorFetches) = (s[15], s[16], s[17], s[18], s[19]);
        EnqueuedJobs = s[20];
        runAsCalls = s[21];
    }

    internal static void ForgetTest() { beforeTest = null; testPhase = 0; Database.ForgetSavepoints(); }

    internal static void StartTest()
    {
        beforeTest = Capture();
        reset();
    }

    internal static void StopTest()
    {
        try
        {
            AsyncRuntime.OrderForTest();
            AsyncRuntime.Drain();
            EventBusRuntime.DeliverForTest();
        }
        finally
        {
            if (beforeTest != null)
            {
                Restore(beforeTest);
                beforeTest = null;
            }
        }
    }

    // Runs work in its own transaction with a fresh set of limits.
    internal static void Isolate(Action action)
    {
        var saved = Capture();
        reset();
        try { action(); }
        finally { Restore(saved); }
    }

    public static void ResetTransaction()
    {
        beforeTest = null;
        inLocator = false;
        reset();
        EventBusRuntime.Reset();
    }
}

public partial class Database
{
    internal static Savepoint InternalSavepoint() => LocalDatabase.SetSavepointHandler?.Invoke() ?? new Savepoint();
    internal static void InternalRollback(Savepoint savepoint)
    {
        if (savepoint != null) LocalDatabase.RollbackHandler?.Invoke(savepoint);
    }

    public partial class QueryLocator
    {
        private List<SObject> evaluated;

        // getQueryLocator consumes one SOQL query when it is called.
        internal QueryLocator Counted()
        {
            EventBusRuntime.CheckQueryable(Query);
            Limits.recordQuery(0);
            try { evaluated = Limits.RunLocator(source ?? (() => Database.query(Query))); }
            catch (LimitException) { throw; }
            // Malformed dynamic SOQL fails where the locator is created.
            catch (global::System.Exception e) when (e.GetType().Name == "ParsingException" && BareWhere(Query)) { throw new QueryException(e.Message); }
            catch (global::System.Exception) { evaluated = null; }
            if (evaluated != null && Query != null) SObject.TrackSelected(Query, evaluated);
            return this;
        }

        private static bool BareWhere(string query) =>
            query != null && global::System.Text.RegularExpressions.Regex.IsMatch(query, @"\bwhere\s+(?:\w+\s*)?(?:$|\border\b|\blimit\b)", global::System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        internal List<SObject> Evaluate()
        {
            if (evaluated != null) return evaluated;
            return source == null ? Database.query(Query) : source();
        }
    }
}

public partial class OrgLimit
{
    private readonly string name;
    private readonly int limit;
    private readonly Func<int> used;

    internal OrgLimit(string name, int limit, Func<int> used = null)
    {
        this.name = name;
        this.limit = limit;
        this.used = used;
    }

    public string getName() => name;

    public string MxName() => getName();
    public int getLimit() => limit;
    public int getValue() => used?.Invoke() ?? 0;
}

public static class OrgLimits
{
    private static readonly (string Name, int Limit)[] Known =
    {
        ("AnalyticsExternalDataSizeMB", 40960), ("ConcurrentAsyncGetReportInstances", 200), ("ConcurrentEinsteinDataInsightsStoryCreation", 5),
        ("ConcurrentEinsteinDiscoveryStoryCreation", 2), ("ConcurrentSyncReportRuns", 20), ("DailyAnalyticsDataflowJobExecutions", 60),
        ("DailyAnalyticsUploadedFilesSizeMB", 51200), ("DailyApiRequests", 15000), ("DailyAsyncApexExecutions", 250000),
        ("DailyAsyncApexTests", 500), ("DailyBulkApiBatches", 15000), ("DailyBulkV2QueryFileStorageMB", 976562), ("DailyBulkV2QueryJobs", 10000),
        ("DailyDeliveredPlatformEvents", 10000), ("DailyDurableGenericStreamingApiEvents", 10000), ("DailyDurableStreamingApiEvents", 10000),
        ("DailyEinsteinDataInsightsStoryCreation", 1000), ("DailyEinsteinDiscoveryPredictAPICalls", 50000), ("DailyEinsteinDiscoveryPredictionsByCDC", 500000),
        ("DailyEinsteinDiscoveryStoryCreation", 100), ("DailyFunctionsApiCallLimit", 50000), ("DailyGenericStreamingApiEvents", 10000),
        ("DailyStandardVolumePlatformEvents", 10000), ("DailyStreamingApiEvents", 10000), ("DailyWorkflowEmails", 2000),
        ("DataStorageMB", 5), ("DurableStreamingApiConcurrentClients", 20), ("FileStorageMB", 20),
        ("HourlyAsyncReportRuns", 1200), ("HourlyDashboardRefreshes", 200), ("HourlyDashboardResults", 5000), ("HourlyDashboardStatuses", 999999999),
        ("HourlyLongTermIdMapping", 100000), ("HourlyManagedContentPublicRequests", 50000), ("HourlyODataCallout", 1000),
        ("HourlyPublishedPlatformEvents", 50000), ("HourlyPublishedStandardVolumePlatformEvents", 1000), ("HourlyShortTermIdMapping", 100000),
        ("HourlySyncReportRuns", 500), ("HourlyTimeBasedWorkflow", 50), ("MassEmail", 10), ("MonthlyPlatformEvents", 750000),
        ("MonthlyPlatformEventsUsageEntitlement", 750000), ("Package2VersionCreates", 6), ("Package2VersionCreatesWithoutValidation", 500),
        ("PermissionSets", 1500), ("PlatformEventTriggersWithParallelProcessing", 5), ("PrivateConnectOutboundCalloutHourlyLimitMB", 0),
        ("PublishCallbackUsageInApex", 524288000), ("SingleEmail", Messaging.SingleEmailLimit), ("StreamingApiConcurrentClients", 20)
    };

    public static List<OrgLimit> getAll() => new(Known.Select(k => new OrgLimit(k.Name, k.Limit, Usage(k.Name))));

    public static Map<string, OrgLimit> getMap()
    {
        var map = new Map<string, OrgLimit>();
        foreach (var limit in getAll()) map.put(limit.getName(), limit);
        return map;
    }

    private static Func<int> Usage(string name) => name switch
    {
        "DailyAsyncApexExecutions" => () => AsyncRuntime.TrackedJobs.Count,
        "HourlyPublishedPlatformEvents" => () => EventBusRuntime.Published,
        "SingleEmail" => () => Messaging.SingleEmailUsed,
        _ => null
    };
}
