namespace Apex.System;

public static partial class TriggerDispatcher
{
    private sealed partial class Row
    {
        public Dictionary<string, object> Hidden;
    }

    private static void RunGuarded<T>(Row[] rows, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler, Deferred defer) where T : Database.SaveResult, new()
    {
        var writes = operation is "insert" or "update" or "upsert";
        if (writes) DropOverlong(rows, allOrNone, operation, defer);
        if (writes && allOrNone && defer == null) FailsAlone(rows, operation, handler);
        if (allOrNone && defer == null || !HasApexTrigger(rows.Select(r => r.Record), operation))
        {
            RunGroups(rows, allOrNone, operation, handler);
            return;
        }
        var savepoint = LocalDatabase.SetSavepointHandler?.Invoke();
        var originals = rows.Select(r => r.Record?.CopyRecord()).ToArray();
        try { RunGroups(rows, allOrNone, operation, handler); }
        catch (DmlException e) when (e.InnerException != null && e.HasDmlErrors && e.DmlErrors.First().Error.statusCode == StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY)
        {
            // An uncaught trigger exception fails every row still in the chunk.
            var error = e.DmlErrors.First().Error;
            Rollback(savepoint);
            var failed = defer?.Errors.Select(x => x.Index).ToHashSet();
            for (var i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                if (row.Record == null) continue;
                row.Record.RestoreFields(originals[i]);
                row.Record.clearErrors();
                row.Held = null;
                row.Unsaved = false;
                if (row.Errors != null || failed?.Contains(row.Index) == true) continue;
                row.Errors = new List<Database.Error> { error };
                defer?.Errors.Add((row.Index, ErrorId(row), error));
            }
        }
    }

    // Values too long for their field are refused before any trigger runs.
    private static void DropOverlong(Row[] rows, bool allOrNone, string operation, Deferred defer)
    {
        if (!HasApexTrigger(rows.Select(r => r.Record), operation)) return;
        foreach (var row in rows)
        {
            if (row.Record?.ApiName == null || EventBusRuntime.IsEvent(row.Record.ApiName)) continue;
            if ((allOrNone && defer == null ? FieldConstraints.Overlong(row.Record, row.Operation == "insert") : Precheck(row, operation)) is not { } errors) continue;
            if (allOrNone && defer == null) throw DmlFailure(operation, row.Index, ErrorId(row), errors[0]);
            row.Errors = errors;
            if (defer != null) defer.Errors.Add((row.Index, ErrorId(row), errors[0]));
        }
    }

    private static void CheckGrown(Row[] rows, TriggerRegistration[] matches)
    {
        foreach (var row in rows)
        {
            if (row.Held != null) CheckChanged(row, matches);
            if (row.Held == null || FieldConstraints.Overlong(row.Record, row.Operation == "insert") is not { } errors) continue;
            var field = errors[0].getFields().FirstOrDefault();
            if (field == null || !row.Held.ContainsKey(field)) continue;
            var label = SoqlCompat.Field(row.Record.ApiName, field)?.getLabel() ?? field;
            var error = Wide11BCompat.Error(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, $"{matches[^1].Name}: data changed by trigger for field {label}: data value too large: (value has been hidden)");
            var id = ErrorId(row);
            var wrapped = new DmlException(DmlMessage(row.Operation, row.Index, id, error), new DmlException(error.message));
            wrapped.AddDmlError(row.Index, id, error);
            throw wrapped;
        }
    }

    // The caller's record keeps its original values until the statement returns.
    private static void Hide(Row[] rows, string operation)
    {
        if (Shared || operation is not ("insert" or "update")) return;
        foreach (var row in rows)
        {
            if (row.Record == null || ReferenceEquals(row.View, row.Record) || EventBusRuntime.IsEvent(row.Record.ApiName)) continue;
            if (operation == "insert" && row.Result?.getId() == null) continue;
            if (operation == "update" && row.Held == null) continue;
            row.Hidden = row.Record.RawSnapshot();
            if (operation == "insert") row.Record.DropField("Id");
            if (row.Held != null)
                foreach (var (field, (had, value)) in row.Held)
                    if (had) row.Record.PutInternal(field, value); else row.Record.DropField(field);
        }
    }

    private static void Unhide(Row[] rows)
    {
        foreach (var row in rows)
            if (row.Hidden != null) { row.Record.RawRestore(row.Hidden); row.Hidden = null; }
    }
}

public partial class SObject
{
    internal Dictionary<string, object> RawSnapshot() => new(fields, fields.Comparer);
    internal void RawRestore(Dictionary<string, object> snapshot)
    {
        fields.Clear();
        foreach (var pair in snapshot) fields[pair.Key] = pair.Value;
    }
}

public static partial class TriggerErrors
{
    public static void AddStatic(object target, object first, object second = null, object third = null)
    {
        if (target == null) throw new NullPointerException(ApexExceptions.NullMessage);
        if (target is not SObject held)
        {
            if (Wide5AObject.UserAddError(target, first, second, third)) return;
            throw new SObjectException("addError is not available on " + target.GetType().Name);
        }
        if (second == null || second is bool) held.addError(Text(first));
        else held.addError(first is SObjectField token ? token.getDescribe().getName() : Text(first), Text(second));
    }
}

public static class AutoNumberState
{
    public static object Capture() => FieldConstraints.CaptureCounters();

    public static void Restore(object state)
    {
        if (state is Dictionary<string, long> saved) FieldConstraints.RestoreCounters(saved);
    }
}

internal static partial class FieldConstraints
{
    internal static Dictionary<string, long> CaptureCounters() => new(Counters, StringComparer.OrdinalIgnoreCase);
    internal static void RestoreCounters(Dictionary<string, long> saved)
    {
        Counters.Clear();
        foreach (var pair in saved) Counters[pair.Key] = pair.Value;
    }

    internal static List<Database.Error> Overlong(SObject record, bool inserting)
    {
        if (record.getOptions()?.AllowFieldTruncation == true) return null;
        if (inserting ? record.Id != null : record.Id == null) return null;
        List<Database.Error> errors = null;
        if (NameTooLong(record))
            (errors ??= new()).add(Error(StatusCode.STRING_TOO_LONG, "Account Name: data value too large: " + record.GetStoredField("Name") + " (max length=255)", "Name"));
        else if (StandardRecordDefaults.Overlong(record) is { } standard) (errors ??= new()).add(standard);
        foreach (var field in For(record) ?? Array.Empty<DescribeFieldResult>())
        {
            var meta = field.Metadata;
            if (meta.AutoNumber || meta.IsNameField || meta.Length is not > 0) continue;
            if (record.GetStoredField(field.getName()) is string text && text.Length > meta.Length.Value)
                (errors ??= new()).add(Error(StatusCode.STRING_TOO_LONG, field.getLabel() + ": data value too large: " + text + " (max length=" + meta.Length.Value + ")", field.getName()));
        }
        return errors;
    }
}

internal static partial class StandardRecordDefaults
{
    internal static Database.Error Overlong(SObject r)
    {
        if (lenient > 0 || CorpusApiRuntime.IsDeletedHandler == null || r.ApiName == "User") return null;
        if (r.ApiName == "Account" && r.GetStoredField("Phone") is string phone && phone.Trim().Length > 40)
            return Err(StatusCode.STRING_TOO_LONG, "Account Phone: data value too large: " + phone + " (max length=40)", "Phone");
        return TooLong(r);
    }

    internal static bool MayLackOwner(SObject r) =>
        r?.ApiName != null && r.GetStoredField("OwnerId") != null && CheckOwnerExists(r, r.Id == null) != null;

    internal static Database.Error CheckOwnerExists(SObject r, bool inserting)
    {
        if (lenient > 0 || r?.ApiName == null || CorpusApiRuntime.IsDeletedHandler == null || r.GetStoredField("OwnerId") == null) return null;
        var type = r.ApiName;
        if (type is not ("Account" or "Contact" or "Lead" or "Opportunity" or "Case" or "Campaign" or "Task" or "Event")
            && !(type.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && SoqlCompat.Field(type, "OwnerId") != null)) return null;
        SObject prior = null;
        if (inserting) { if (r.Id != null) return null; }
        else if (r.Id == null || (prior = CorpusApiRuntime.Stored(r.Id)) == null) return null;
        if (Changed(r, prior, "OwnerId") is not { } owner) return null;
        var full = owner.to15();
        if (full == SecurityRuntime.DefaultUserId.to15() || full == UserInfo.getUserId()?.to15()) return null;
        var prefix = full[..3];
        if (prefix == "005") { if (CorpusApiRuntime.All("User").Any(u => u.Id?.to15() == full)) return null; }
        else if (prefix != "00G") return null;
        if (CorpusApiRuntime.Stored(owner) != null) return null;
        return Err(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
    }
}
