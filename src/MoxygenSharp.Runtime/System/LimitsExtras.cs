namespace Apex.System;

public static partial class Limits
{
    private static int aggregates, locatorRows, immediateDml, cursors, cursorRows, paginationCursors, paginationRows, cursorFetches, fieldSetDescribes;

    private static void ResetExtra() =>
        aggregates = locatorRows = immediateDml = cursors = cursorRows = paginationCursors = paginationRows = cursorFetches = fieldSetDescribes = 0;

    internal static void RecordAggregate() => enforce(++aggregates, getLimitAggregateQueries(), "Too many aggregate queries: " + aggregates);
    internal static List<SObject> RecordLocator(List<SObject> rows) { locatorRows += rows?.Count ?? 0; return rows; }
    internal static void RecordImmediateDml() => enforce(++immediateDml, getLimitPublishImmediateDML(), "Too many DML statements on immediate publish events: " + immediateDml);
    internal static void RecordCursor(int rows) { cursors++; cursorRows += rows; }
    internal static void RecordPaginationCursor(int rows) { paginationCursors++; paginationRows += rows; }
    internal static void RecordCursorFetch() => enforce(++cursorFetches, getLimitFetchCallsOnApexCursor(), "Too many fetch calls on Apex cursors: " + cursorFetches);
    internal static void RecordFieldSetDescribe() => fieldSetDescribes++;

    public static int getAggregateQueries() => aggregates;
    public static int getLimitAggregateQueries() => 300;
    public static int getQueryLocatorRows() => locatorRows;
    public static int getLimitQueryLocatorRows() => 10000;
    public static int getPublishImmediateDML() => immediateDml;
    public static int getLimitPublishImmediateDML() => 150;
    public static int getPublishImmediateDml() => immediateDml;
    public static int getLimitPublishImmediateDml() => 150;
    public static int getMobilePushApexCalls() => 0;
    public static int getLimitMobilePushApexCalls() => 10;
    public static int getApexCursors() => cursors;
    public static int getLimitApexCursors() => 50;
    public static int getApexCursorRows() => cursorRows;
    public static int getLimitApexCursorRows() => 50000000;
    public static int getApexPaginationCursors() => paginationCursors;
    public static int getLimitApexPaginationCursors() => 50;
    public static int getApexPaginationCursorRows() => paginationRows;
    public static int getLimitApexPaginationCursorRows() => 100000;
    public static int getFetchCallsOnApexCursor() => cursorFetches;
    public static int getLimitFetchCallsOnApexCursor() => 100;

    // Retired describe and script limits that Apex still accepts.
    public static int getFieldSetsDescribes() => fieldSetDescribes;
    public static int getLimitFieldSetsDescribes() => 100;
    public static int getFieldsDescribes() => 0;
    public static int getLimitFieldsDescribes() => 100;
    public static int getChildRelationshipsDescribes() => 0;
    public static int getLimitChildRelationshipsDescribes() => 100;
    public static int getPicklistDescribes() => 0;
    public static int getLimitPicklistDescribes() => 100;
    public static int getRecordTypesDescribes() => 0;
    public static int getLimitRecordTypesDescribes() => 100;
    public static int getFindSimilarCalls() => 0;
    public static int getLimitFindSimilarCalls() => 10;
    public static int getRunAs() => 0;
    public static int getLimitRunAs() => 20;
    public static int getSavepoints() => 0;
    public static int getLimitSavepoints() => 20;
    public static int getSavepointRollbacks() => 0;
    public static int getLimitSavepointRollbacks() => 20;
    public static int getScriptStatements() => 0;
    public static int getLimitScriptStatements() => 200000;
}

public class OrgLimit
{
    private readonly string name;
    private readonly int max;
    private readonly Func<int> used;
    internal OrgLimit(string name, int max, Func<int> used) { this.name = name; this.max = max; this.used = used; }
    public string getName() => name;
    public int getLimit() => max;
    public int getValue() => used();
}

public static class OrgLimits
{
    public static Map<string, OrgLimit> getMap()
    {
        var email = Messaging.SingleEmailUsage;
        var limits = new[]
        {
            new OrgLimit("DailyApiRequests", 15000, () => 0),
            new OrgLimit("DailyAsyncApexExecutions", 250000, () => AsyncRuntime.TrackedJobs.Count),
            new OrgLimit("DailyAsyncApexTests", 10000, () => 0),
            new OrgLimit("DailyBulkApiBatches", 15000, () => 0),
            new OrgLimit("DailyDurableStreamingApiEvents", 1000000, () => 0),
            new OrgLimit("DailyWorkflowEmails", 2000000, () => 0),
            new OrgLimit("DataStorageMB", 1024, () => 0),
            new OrgLimit("FileStorageMB", 10240, () => 0),
            new OrgLimit("HourlyPublishedPlatformEvents", 250000, () => EventBus.Published),
            new OrgLimit("MassEmail", 5000, () => Messaging.sentMassEmails().Count),
            new OrgLimit("SingleEmail", email.Max, () => Messaging.SingleEmailUsage.Used),
        };
        var map = new Map<string, OrgLimit>();
        foreach (var limit in limits) map.put(limit.getName(), limit);
        return map;
    }

    public static List<OrgLimit> getAll() => getMap().values();
}
