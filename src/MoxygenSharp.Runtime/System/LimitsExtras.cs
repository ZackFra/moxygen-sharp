namespace Apex.System;

public static partial class Limits
{
    private static int cursors, cursorRows, paginationCursors, paginationRows, cursorFetches;

    private static void ResetExtra() => cursors = cursorRows = paginationCursors = paginationRows = cursorFetches = 0;

    internal static void RecordCursor(int rows) { cursors++; cursorRows += rows; }
    internal static void RecordPaginationCursor(int rows) { paginationCursors++; paginationRows += rows; }
    internal static void RecordCursorFetch() => enforce(++cursorFetches, getLimitFetchCallsOnApexCursor(), "Too many fetch calls on Apex cursors: " + cursorFetches);

    public static int getPublishImmediateDml() => publishImmediateDml;
    public static int getLimitPublishImmediateDml() => 150;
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
    public static int getFieldsDescribes() => 0;
    public static int getLimitFieldsDescribes() => 100;
    public static int getRunAs() => dmlStatements;
    public static int getLimitRunAs() => 150;
    public static int getSavepoints() => dmlStatements;
    public static int getLimitSavepoints() => 150;
    public static int getSavepointRollbacks() => dmlStatements;
    public static int getLimitSavepointRollbacks() => 150;
    public static int getScriptStatements() => 0;
    public static int getLimitScriptStatements() => 200000;
}
