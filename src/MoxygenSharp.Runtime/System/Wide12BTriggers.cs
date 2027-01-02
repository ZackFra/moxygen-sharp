namespace Apex.System;

public static partial class TriggerDispatcher
{
    private static readonly Dictionary<TriggerFrame, string> FrameNames = new();

    // A record held by a before trigger cannot be updated or deleted from inside it.
    private static void CheckSelfReference(List<SObject> records, string operation)
    {
        if (Frames.Count == 0 || operation is not ("update" or "delete")) return;
        for (var i = 0; i < records.Count; i++)
        {
            if (records[i]?.Id is not { } id) continue;
            foreach (var frame in Frames)
            {
                if (!frame.IsBefore || !(frame.IsUpdate || frame.IsDelete && operation == "delete")) continue;
                if (frame.OldMap?.ContainsKey(id) != true || !FrameNames.TryGetValue(frame, out var name)) continue;
                throw DmlFailure(operation, i, id.ToString(), new Database.Error
                {
                    statusCode = StatusCode.SELF_REFERENCE_FROM_TRIGGER,
                    message = $"Object (id = {id.to15()}) is currently in trigger {name}, therefore it cannot recursively {operation} itself"
                });
            }
        }
    }

    // Upsert finishes its inserts before it starts its updates.
    private static void RunGroups<T>(Row[] rows, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new()
    {
        if (operation == "upsert" && rows.Any(r => r.Operation == "insert") && rows.Any(r => r.Operation == "update"))
        {
            RunChunk(rows.Where(r => r.Operation == "insert").ToArray(), allOrNone, operation, handler);
            RunChunk(rows.Where(r => r.Operation == "update").ToArray(), allOrNone, operation, handler);
            return;
        }
        RunChunk(rows, allOrNone, operation, handler);
    }

    private static SObject[] Unsaved(List<SObject> records, string operation) =>
        operation is "insert" or "upsert" ? records.Where(r => r != null && r.Id == null).ToArray() : Array.Empty<SObject>();

    private static Row[] Live(Row[] rows, string operation) =>
        operation == "delete" && CorpusApiRuntime.IsDeletedHandler != null
            ? rows.Where(r => r.Record?.Id == null || !CorpusApiRuntime.IsDeleted(r.Record.Id)).ToArray() : rows;

    private static bool RetryBefore(bool rejected, Row[] rows, Row[] succeeded) =>
        rejected && succeeded.Length > 0 && HasRelevant(new List<SObject>(rows.Select(r => r.Record)), rows[0].Operation);

    private static void PrepareFrame(Row[] rows, string timing, string operation, string trigger)
    {
        var frame = Frames.Peek();
        FrameNames[frame] = trigger;
        if (frame.NewRecords != null) frame.NewRecords.Frozen = true;
        if (frame.OldRecords != null) frame.OldRecords.Frozen = true;
        foreach (var row in rows)
        {
            if (timing == "before" && operation == "insert" && !ReferenceEquals(row.View, row.Record)) row.View.CopyCloneMark(row.Record);
            if (operation == "update" && row.Old != null) row.Old.ErrorsRefused = true;
        }
    }

    private static void EndFrame()
    {
        var frame = Frames.Peek();
        FrameNames.Remove(frame);
        if (frame.NewRecords != null) frame.NewRecords.Frozen = false;
        if (frame.OldRecords != null) frame.OldRecords.Frozen = false;
    }
}

public partial class List<T>
{
    internal bool Frozen;

    internal List<T> Writable() => Frozen ? throw new SObjectException("DML statement cannot operate on trigger.new or trigger.old") : this;
}

public partial class SObject
{
    private void BeforeTriggerError(string field)
    {
        if (ErrorsRefused) throw new FinalException("SObject row does not allow errors");
        // A later error on the record replaces the earlier one.
        if (string.IsNullOrWhiteSpace(field) && triggerErrors != null && TriggerDispatcher.Current != null)
            triggerErrors.RemoveAll(e => e.getFields().Count == 0 && e.statusCode == StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION);
    }
}
