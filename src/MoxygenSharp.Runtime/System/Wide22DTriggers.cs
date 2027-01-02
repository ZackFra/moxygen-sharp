using System.Runtime.CompilerServices;

namespace Apex.System;

// Trigger rules observed on a Salesforce org.
public static partial class TriggerDispatcher
{
    private static readonly ConditionalWeakTable<SObject, object> HeldRows = new();

    internal static int Depth => Frames.Count;

    internal static bool InRecordTrigger => Frames.Count > 0 && FrameNames.ContainsKey(Frames.Peek());

    private static void HoldRows(Row[] rows, string operation)
    {
        foreach (var row in rows)
        {
            if (row.View != null && !ReferenceEquals(row.View, row.Record)) HeldRows.AddOrUpdate(row.View, row);
            if (row.Old != null && !ReferenceEquals(row.Old, row.Record)) HeldRows.AddOrUpdate(row.Old, row);
            if (operation == "undelete" && row.Restored != null && row.View != null) RollupRuntime.Pin(row.View, row.Restored.Before);
        }
    }

    private static void ReleaseRows(Row[] rows, string timing, string operation)
    {
        foreach (var row in rows)
        {
            if (row.View != null) HeldRows.Remove(row.View);
            if (row.Old != null) HeldRows.Remove(row.Old);
            // An Id assigned by a before trigger is ignored.
            if (timing == "before" && row.Baseline != null && !ReferenceEquals(row.View, row.Record) && !Equals(row.View.Id, row.Baseline.Id))
            {
                if (row.Baseline.Id is { } id) row.View.PutInternal("Id", id); else row.View.DropField("Id");
            }
        }
    }

    private static List<T> ExecuteChecked<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new()
    {
        if (Frames.Count == 0 || records == null || operation == "insert") return ExecuteCore(records, allOrNone, operation, handler);
        T[] refused = null;
        for (var i = 0; i < records.Count; i++)
        {
            var record = records[i];
            if (record == null) continue;
            if (HeldRows.TryGetValue(record, out _)) throw new SObjectException("DML statement cannot operate on trigger.new or trigger.old");
            if (record.Id is not { } id || SelfReference(id, operation) is not { } error) continue;
            if (allOrNone) throw DmlFailure(operation, i, id.ToString(), error);
            (refused ??= new T[records.Count])[i] = Wide11BCompat.Failed<T>(error, id);
        }
        return refused == null ? ExecuteCore(records, allOrNone, operation, handler)
            : Wide11BCompat.Splice(records, refused, kept => ExecuteCore(kept, allOrNone, operation, handler));
    }

    private static Database.Error SelfReference(ID id, string operation)
    {
        var verb = operation == "upsert" ? "update" : operation;
        foreach (var frame in Frames)
        {
            var held = frame.IsBefore
                ? (frame.IsUpdate && verb is "update" or "delete" || frame.IsDelete && verb == "delete") && frame.OldMap?.ContainsKey(id) == true
                : frame.IsUndelete && verb == "delete" && frame.NewMap?.ContainsKey(id) == true
                  || frame.IsDelete && verb == "undelete" && frame.OldMap?.ContainsKey(id) == true;
            if (held && FrameNames.TryGetValue(frame, out var name))
                return Wide11BCompat.Error(StatusCode.SELF_REFERENCE_FROM_TRIGGER, $"Object (id = {id.to15()}) is currently in trigger {name}, therefore it cannot recursively {verb} itself");
        }
        return null;
    }

    // ---------- Values checked before triggers run ----------

    private static List<Database.Error> Precheck(Row row, string operation) =>
        FieldConstraints.Overlong(row.Record, row.Operation == "insert") ?? FieldConstraints.Malformed(row.Record, row.Operation == "insert", operation == "insert");

    // A lone row fails with the error the save itself would give.
    private static void FailsAlone<T>(Row[] rows, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new()
    {
        if (rows.Length != 1 || rows[0].Record?.ApiName is not { } name || EventBusRuntime.IsEvent(name)) return;
        var inserting = rows[0].Operation == "insert";
        if (FieldConstraints.Malformed(rows[0].Record, inserting, operation == "insert") is not { } errors || !HasApexTrigger(new[] { rows[0].Record }, operation)) return;
        if (rows[0].Record.Id == null || !inserting)
        {
            var found = new FieldConstraints.Batch().Check(rows[0].Record, inserting ? null : Find(rows[0].Record.Id));
            if (found.Count > 0) errors = found;
        }
        throw DmlFailure(operation, rows[0].Index, ErrorId(rows[0]), errors[0]);
    }

    private static void CheckChanged(Row row, TriggerRegistration[] matches)
    {
        var inserting = row.Operation == "insert";
        var prior = inserting ? null : row.Old;
        string label = null, text = null;
        if (row.Held.ContainsKey("OwnerId") && row.Record.GetStoredField("OwnerId") == null && (inserting || prior?.GetStoredField("OwnerId") != null))
            (label, text) = ("Owner ID", "owner cannot be blank");
        else if (FieldConstraints.Malformed(row.Record, inserting, false, prior) is { } errors)
        {
            var field = errors[0].getFields().FirstOrDefault();
            if (field == null || !row.Held.ContainsKey(field)) return;
            label = SoqlCompat.Field(row.Record.ApiName, field)?.getLabel() ?? field;
            text = errors[0].statusCode == StatusCode.NUMBER_OUTSIDE_VALID_RANGE
                ? "value outside of valid range on numeric field: (value has been hidden)"
                : errors[0].message[(errors[0].message.IndexOf("bad value", StringComparison.Ordinal))..];
        }
        else
            foreach (var field in row.Held.Keys)
                if (FieldConstraints.WrongTarget(row.Record, field) is { } wrong) { (label, text) = wrong; break; }
        if (text == null) return;
        var error = Wide11BCompat.Error(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, $"{matches[^1].Name}: data changed by trigger for field {label}: {text}");
        var id = ErrorId(row);
        var wrapped = new DmlException(DmlMessage(row.Operation, row.Index, id, error), new DmlException(error.message));
        wrapped.AddDmlError(row.Index, id, error);
        throw wrapped;
    }

    // ---------- Roll-up summaries ----------

    private sealed partial class Row
    {
        public RollupChange Restored;
    }

    // Undeleting a parent restores its children, and its summaries are computed again afterwards.
    private static void AddRestored(Row[] rows, List<RollupChange> changes)
    {
        foreach (var row in rows) MergeTriggers.ForgetMaster(row.Record);
        if (!RollupRuntime.Any) return;
        foreach (var row in rows)
        {
            row.Restored = null;
            if (row.Operation != "undelete" || row.Record?.Id is not { } id) continue;
            var summaries = RollupRuntime.SummariesOn(row.Record.ApiName);
            if (summaries.Length == 0 || Find(id) is not { } parent) continue;
            var change = new RollupChange { Parent = summaries[0].Summary.Parent, Id = id };
            foreach (var (child, summary) in summaries)
            {
                var kids = CorpusApiRuntime.All(child).Where(k => k?.Id != null && !CorpusApiRuntime.IsDeleted(k.Id) && id.Equals(RollupRuntime.ParentId(k, summary.ForeignKey))).Select(k => k.Id).ToHashSet();
                if (kids.Count == 0) continue;
                change.Before[summary.Field.getName()] = RollupRuntime.ReadBefore(parent, summary.Field, kids, Array.Empty<SObject>());
            }
            if (change.Before.Count == 0) continue;
            change.Children.Add(row);
            row.Restored = change;
            changes.Add(change);
        }
    }

    // A failed summary update is reported against the child rows that caused it.
    private static void ReportOnChildren(IEnumerable<RollupChange> group)
    {
        DmlException exception = null;
        foreach (var (child, error) in group.SelectMany(c => c.Children.SelectMany(r => r.Record.getErrors().Select(e => (r, e)))).OrderBy(x => x.r.Index))
        {
            var id = ErrorId(child);
            exception ??= new DmlException(DmlMessage(child.Operation, child.Index, id, error));
            exception.AddDmlError(child.Index, id, error);
            child.Record.clearErrors();
        }
        if (exception != null) throw exception;
    }
}

internal static partial class RollupRuntime
{
    internal static (string Child, Summary Summary)[] SummariesOn(string parent) =>
        byChild.SelectMany(p => p.Value.Where(s => string.Equals(s.Parent, parent, StringComparison.OrdinalIgnoreCase)).Select(s => (p.Key, s))).ToArray();
}

internal static partial class FieldConstraints
{
    internal static List<Database.Error> Malformed(SObject record, bool inserting, bool plainInsert, SObject prior = null)
    {
        if (record?.ApiName == null || StandardRecordDefaults.LenientWrites || CorpusApiRuntime.IsDeletedHandler == null) return null;
        if (inserting && record.Id != null)
            return plainInsert && Find(record) ? new List<Database.Error> { Error(StatusCode.INVALID_FIELD_FOR_INSERT_UPDATE, "cannot specify Id in an insert call", "Id") } : null;
        var fields = For(record);
        if (fields == null) return null;
        if (!inserting)
        {
            if (record.Id == null) return null;
            prior ??= TriggerDispatcher.Find(record.Id);
            if (prior == null) return null;
        }
        List<Database.Error> errors = null;
        foreach (var field in fields)
        {
            var meta = field.Metadata;
            var name = field.getName();
            if (meta.AutoNumber || meta.IsNameField || !record.isSet(name)) continue;
            var value = record.GetStoredField(name);
            if (IsBlank(value)) continue;
            if (OutOfRange(field, value, prior) is { } range) { (errors ??= new()).Add(range); continue; }
            if (!meta.Restricted || value is not string choice || prior != null && Equals(prior.GetStoredField(name), choice)) continue;
            var allowed = new HashSet<string>(field.getPicklistValues().Select(entry => entry.getValue()), StringComparer.OrdinalIgnoreCase);
            if (allowed.Count == 0) continue;
            var choices = field.getType() == DisplayType.MULTIPICKLIST ? choice.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : new[] { choice };
            if (choices.FirstOrDefault(c => !allowed.Contains(c)) is { } invalid)
                (errors ??= new()).Add(Error(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, field.getLabel() + ": bad value for restricted picklist field: " + invalid, name));
        }
        return errors;

        static bool Find(SObject r) => TriggerDispatcher.Find(r.Id) != null;
    }

    internal static (string, string)? WrongTarget(SObject record, string name)
    {
        if (!name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || DataCompatRuntime.AsId(record.GetStoredField(name)) is not { } id) return null;
        if (SoqlCompat.Field(record.ApiName, name) is not { } field || field.getType() != DisplayType.REFERENCE) return null;
        var targets = field.getReferenceTo();
        if (targets == null || targets.Count != 1 || SchemaCatalog.TypeFromId(id)?.ToString() is not { } actual) return null;
        var wanted = targets[0].ToString();
        return SoqlCompat.Same(actual, wanted) || targets[0].getKeyPrefix() == id.to15()[..3] ? null : (field.getLabel(), "id value of incorrect type: " + ID.valueOf(id.to15()));
    }
}


public partial class Map<TKey, TValue>
{
    internal bool Frozen;
    private void Mutable() { if (Frozen) throw new FinalException("Collection is read-only"); }
}

// ---------- addError ----------

public partial class SObject
{
    private bool ChecksErrorFields => CorpusApiRuntime.IsDeletedHandler != null && ApiName != null && (StrictObject(ApiName) || Wide16CDescribe.IsDeclared(ApiName));

    private static string ErrorText(string message) =>
        message ?? (CorpusApiRuntime.IsDeletedHandler != null ? throw new NullPointerException("Argument cannot be null.") : null);

    private static string ErrorText(Exception error) =>
        error == null && CorpusApiRuntime.IsDeletedHandler != null ? throw new NullPointerException(ApexExceptions.NullMessage) : error?.getMessage();

    private void NamedError(string field, string message)
    {
        ErrorText(message);
        if (field != null && ChecksErrorFields)
        {
            var local = ProjectNamespace.Prefix != null ? ProjectNamespace.Local(field) : field;
            if (field.Length == 0 || field.Contains('.') || !fields.ContainsKey(local) && KnownFor() is { } known && !known.Fields.Contains(local)
                && (StrictObject(ApiName) || local.Contains("__")))
                throw new SObjectException("No field found with name: " + field);
        }
        AddTriggerError(field, message);
    }

    private void TokenError(SObjectField token, string message)
    {
        ErrorText(message);
        var d = token?.getDescribe();
        if (d != null && ChecksErrorFields && d.getSObjectType()?.ToString() is { } owner && !SoqlCompat.Same(owner, ApiName)
            && (StrictObject(owner) || Wide16CDescribe.IsDeclared(owner)))
            throw new SObjectException($"No field found with name: {d.getName()} for SObject type {ApiName}");
        AddTriggerError(d?.getName(), message);
    }

    // One error per field; a later one replaces it in place.
    private static void Keep(List<Database.Error> errors, Database.Error error)
    {
        var key = error.getFields().FirstOrDefault() ?? "";
        var at = errors.FindIndex(e => e.statusCode == StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION && string.Equals(e.getFields().FirstOrDefault() ?? "", key, StringComparison.OrdinalIgnoreCase));
        if (at >= 0) errors[at] = error; else errors.Add(error);
    }

    private List<Database.Error> AllErrors() => strayErrors != null ? new List<Database.Error>(strayErrors.Concat(triggerErrors ?? new())) : triggerErrors == null ? new() : new List<Database.Error>(triggerErrors);

    internal List<Database.Error> SaveErrors() => AllErrors();
    internal List<Database.Error> FirstError() => new() { AllErrors()[0] };

    // getErrors lists the record error first, then field errors by name.
    private static List<Database.Error> Listed(List<Database.Error> errors) =>
        new(errors.Count < 2 ? errors : errors.OrderBy(e => e.getFields().FirstOrDefault() ?? "", StringComparer.OrdinalIgnoreCase)) { Frozen = errors.Count > 0 };
}
