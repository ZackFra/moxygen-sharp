namespace Apex.System;

public static class Limits
{
    private static int queries;
    private static int dmlStatements;
    private static int queryRows;

    public static int getQueries() => queries;
    public static int getLimitQueries() => 100;
    public static int getDmlStatements() => dmlStatements;
    public static int getLimitDmlStatements() => 150;
    public static int getQueryRows() => queryRows;
    public static int getCpuTime() => 0;
    public static int getHeapSize() => 0;

    public static void recordQuery(int rows)
    {
        queries++;
        queryRows += rows;
    }

    public static void recordDml() => dmlStatements++;

    public static void reset()
    {
        queries = 0;
        dmlStatements = 0;
        queryRows = 0;
    }
}

public static class Trigger
{
    public static bool isExecuting => false;
    public static bool isBefore => false;
    public static bool isAfter => false;
    public static bool isInsert => false;
    public static bool isUpdate => false;
    public static bool isDelete => false;
    public static bool isUndelete => false;
    public static List<SObject> @new => new();
    public static List<SObject> old => new();
    public static Map<ID, SObject> newMap => new();
    public static Map<ID, SObject> oldMap => new();
    public static int size => 0;
}

public class Blob
{
    private readonly byte[] data;
    public Blob(byte[] data) { this.data = data ?? Array.Empty<byte>(); }
    public static Blob valueOf(string value) => new(global::System.Text.Encoding.UTF8.GetBytes(value ?? string.Empty));
    public int size() => data.Length;
    public override string ToString() => global::System.Text.Encoding.UTF8.GetString(data);
    public string toString() => ToString();
}

public static class EncodingUtil
{
    public static string base64Encode(Blob input) => Convert.ToBase64String(input == null ? Array.Empty<byte>() : global::System.Text.Encoding.UTF8.GetBytes(input.ToString()));
    public static Blob base64Decode(string input) => new(Convert.FromBase64String(input ?? string.Empty));
    public static string urlEncode(string input, string encoding) => Uri.EscapeDataString(input ?? string.Empty);
    public static string convertToHex(Blob input) => Convert.ToHexString(global::System.Text.Encoding.UTF8.GetBytes(input?.ToString() ?? string.Empty));
}

public static class ApexPages
{
    public static void addMessage(object message) { }
    public static bool hasMessages() => false;
}
