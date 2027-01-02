namespace Apex.System;

public static partial class Limits
{
    private const int HeapBase = 1000;
    private const int HeapCeiling = 1000000;
    private static long heapStart = GC.GetAllocatedBytesForCurrentThread();

    private static void ResetHeap() => heapStart = GC.GetAllocatedBytesForCurrentThread();

    // An estimate that grows with allocations and levels off far below the limit,
    // because the runtime allocates much more than Apex retains.
    private static int HeapEstimate()
    {
        var used = global::System.Math.Max(0, GC.GetAllocatedBytesForCurrentThread() - heapStart) / 16.0;
        return HeapBase + (int)(HeapCeiling * (used / (used + HeapCeiling)));
    }
}

public static partial class RecipesCompat
{
    private static readonly global::System.Collections.Generic.Dictionary<string, (string Name, bool Desktop, bool Mobile, bool Slack)> NotificationChannels = new(StringComparer.OrdinalIgnoreCase);

    private static void RegisterChannels(string name, global::System.Xml.Linq.XElement root) =>
        NotificationChannels[name] = (Text(root, "customNotifTypeName"), Text(root, "desktop") == "true", Text(root, "mobile") == "true", Text(root, "slack") == "true");

    private static void FillNotification(string name, SObject record)
    {
        var now = Datetime.now();
        var user = UserInfo.getUserId();
        var c = NotificationChannels[name];
        if (c.Name != null) record.PutInternal("CustomNotifTypeName", c.Name);
        record.PutInternal("Desktop", c.Desktop);
        record.PutInternal("Mobile", c.Mobile);
        record.PutInternal("IsSlack", c.Slack);
        record.PutInternal("IsDeleted", false);
        record.PutInternal("CreatedDate", now);
        record.PutInternal("LastModifiedDate", now);
        record.PutInternal("SystemModstamp", now);
        record.PutInternal("CreatedById", user);
        record.PutInternal("LastModifiedById", user);
    }
}
