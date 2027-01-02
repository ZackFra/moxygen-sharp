using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class TriggerDispatcher
{
    private sealed partial class Row
    {
        // Values the caller held before a before trigger changed them.
        public Dictionary<string, (bool Had, object Value)> Held;
        public bool Unsaved;
        public List<Database.Error> Aside;
    }

    private sealed class Deferred
    {
        public readonly List<(int Index, string Id, Database.Error Error)> Errors = new();
        public DmlException Original;
    }

    private static readonly Dictionary<Row, Deferred> Deferrals = new();

    private static bool HasApexTrigger(IEnumerable<SObject> records, string operation)
    {
        if (!HasTriggers) return false;
        var types = new HashSet<string>(records.Where(r => r?.ApiName != null).Select(r => r.ApiName), StringComparer.OrdinalIgnoreCase);
        return Registrations.Any(t => types.Contains(t.SObjectName) && t.Events.Any(e =>
            operation == "upsert" ? e.EndsWith("insert") || e.EndsWith("update") : e.EndsWith(operation)));
    }

    private static List<T> ExecuteHeld<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new()
    {
        List<(SObject, List<Database.Error>)> aside = null;
        if (records != null && CorpusApiRuntime.IsDeletedHandler != null)
            foreach (var r in records)
                if (r != null && r.SetAsideErrors() is { } kept) (aside ??= new()).Add((r, kept));
        try { return ExecuteChecked(records, allOrNone, operation, handler); }
        finally { if (aside != null) foreach (var (r, kept) in aside) r.PutBackErrors(kept); }
    }

    private static void RunStatement<T>(List<SObject> records, int size, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler, List<T> results) where T : Database.SaveResult, new()
    {
        var chunks = new List<Row[]>();
        var mixed = records.Count > 1 && records.All(r => r?.ApiName != null) && records.Any(r => !SoqlCompat.Same(r.ApiName, records[0].ApiName))
            && !records.Any(r => r.ApiName.EndsWith("__e", StringComparison.OrdinalIgnoreCase)) && HasApexTrigger(records, operation);
        for (var start = 0; start < records.Count;)
        {
            var end = start;
            while (end < records.Count && end - start < size && (!mixed || SoqlCompat.Same(records[end].ApiName, records[start].ApiName))) end++;
            var rows = new Row[end - start];
            for (var i = start; i < end; i++)
                rows[i - start] = new Row { Index = i, Record = records[i], Operation = operation == "upsert" ? (records[i]?.Id == null ? "insert" : "update") : operation };
            chunks.Add(rows);
            start = end;
        }

        var defer = allOrNone && records.Count > 1 && operation != "undelete" && records.All(r => r != null && r.ApiName?.EndsWith("__e", StringComparison.OrdinalIgnoreCase) != true)
            && HasApexTrigger(records, operation) ? new Deferred() : null;
        try
        {
            foreach (var rows in chunks)
            {
                if (defer != null) foreach (var r in rows) Deferrals[r] = defer;
                RunGuarded(rows, allOrNone, operation, handler, defer);
            }
            if (defer?.Errors.Count > 0)
            {
                var errors = defer.Errors.OrderBy(e => e.Index).ToArray();
                var first = errors[0];
                if (defer.Original != null && defer.Original.DmlErrors.SequenceEqual(errors)) throw defer.Original;
                var exception = new DmlException(DmlMessage(operation, first.Index, first.Id, first.Error));
                foreach (var e in errors) exception.AddDmlError(e.Index, e.Id, e.Error);
                throw exception;
            }
        }
        finally
        {
            foreach (var rows in chunks)
                foreach (var r in rows)
                {
                    if (defer != null) Deferrals.Remove(r);
                    Release(r);
                    if (r.Aside != null) r.Record.PutBackErrors(r.Aside);
                }
        }
        foreach (var rows in chunks)
            foreach (var row in rows)
                results.add(row.Errors != null
                    ? new T { success = false, errors = row.Errors, id = row.Operation == "insert" ? null : row.Record.Id?.ToString() }
                    : (T)row.Result);
    }

    private static Deferred DeferralOf(Row[] rows) => rows.Length > 0 && Deferrals.Count > 0 && Deferrals.TryGetValue(rows[0], out var d) ? d : null;

    // In an all-or-none statement the rows that passed still reach their after triggers.
    // An error added to the caller's own record during a trigger does not stop the save.
    private static void SetAside(Row[] rows)
    {
        foreach (var row in rows)
            if (row.Record != null && !ReferenceEquals(row.View, row.Record) && row.Record.SetAsideErrors() is { } kept)
                (row.Aside ??= new List<Database.Error>()).AddRange(kept);
    }

    private static bool Collect(Row[] rows, bool allOrNone, string operation)
    {
        if (!allOrNone || DeferralOf(rows) is not { } defer) return CollectErrors(rows, allOrNone, operation);
        var any = false;
        foreach (var row in rows)
        {
            if (row.Record == null || !row.Record.hasErrors()) continue;
            row.Errors = row.Record.FirstError();
            row.Record.clearErrors();
            foreach (var e in row.Errors) defer.Errors.Add((row.Index, ErrorId(row), e));
            any = true;
        }
        return any;
    }

    private static List<T> SaveRows<T>(Row[] ready, List<SObject> list, ValidationRuleRuntime.Batch validation, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new()
    {
        if (list.Count == 0) return new List<T>();
        var defer = allOrNone ? DeferralOf(ready) : null;
        List<T> saved;
        if (defer == null || validation == null) saved = validation != null ? validation.Save(list, allOrNone, handler) : handler(list, allOrNone);
        else
        {
            try { saved = validation.Save(list, true, handler); }
            catch (DmlException e) when (e.HasDmlErrors && e.InnerException == null)
            {
                var known = e.DmlErrors.ToArray();
                var again = new ValidationRuleRuntime.Batch(list, operation);
                saved = again.Save(list, false, (kept, _) => handler(kept, true));
                if (saved.All(s => s.isSuccess())) throw;
                for (var i = 0; i < ready.Length; i++)
                {
                    if (saved[i].isSuccess()) continue;
                    var hit = known.FirstOrDefault(k => k.Index == i);
                    var error = hit.Error ?? saved[i].getErrors().FirstOrDefault();
                    if (error == null) throw;
                    defer.Original ??= e;
                    defer.Errors.Add((ready[i].Index, hit.Error != null ? hit.Id : ErrorId(ready[i]), error));
                }
            }
        }
        if (!allOrNone && saved != null && saved.Count == ready.Length)
            for (var i = 0; i < ready.Length; i++)
                if (saved[i] is { success: false } failed && operation is "insert" or "update" or "upsert" && ready[i].Record != null
                    && failed.getErrors().Any(x => x.statusCode is StatusCode.REQUIRED_FIELD_MISSING or StatusCode.INVALID_CROSS_REFERENCE_KEY or "INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY" or StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION or StatusCode.DUPLICATE_VALUE or StatusCode.ENTITY_IS_DELETED))
                    ready[i].Unsaved = true;
        return saved;
    }

    private static bool RetryUnsaved(Row[] ready, Row[] succeeded)
    {
        var failed = ready.Where(r => r.Unsaved).ToArray();
        if (failed.Length == 0) return false;
        foreach (var r in failed) r.Unsaved = false;
        if (succeeded.Length == 0 || !HasApexTrigger(ready.Select(r => r.Record), ready[0].Operation)) return false;
        foreach (var r in failed) r.Errors = r.Result.getErrors();
        return true;
    }

    private static string Trace(TriggerRegistration trigger, Exception apex)
    {
        var owner = trigger.Body.Method.DeclaringType;
        if (owner == null || !ExceptionOrigin.IsUser(owner.Assembly)) return "";
        var text = apex.getStackTraceString() ?? "";
        var lines = new List<string>();
        var head = "Class." + ApexExceptions.QualifiedName(owner) + ".";
        foreach (var line in text.Split('\n'))
        {
            if (!line.StartsWith("Class.", StringComparison.Ordinal)) break;
            var m = Regex.Match(line, @": line (\d+), column \d+$");
            if (!m.Success) break;
            if (line.StartsWith(head, StringComparison.Ordinal))
            {
                lines.Add($"Trigger.{trigger.Name}: line {m.Groups[1].Value}, column 1");
                return "\n\n" + string.Join("\n", lines);
            }
            if (IsOtherTrigger(line)) break;
            lines.Add(line.Substring(0, m.Index) + $": line {m.Groups[1].Value}, column 1");
        }
        lines.Add($"Trigger.{trigger.Name}: line 1, column 1");
        return "\n\n" + string.Join("\n", lines);
    }

    // ---------- Trigger changes stay off the caller's record ----------

    private static readonly bool Shared = Environment.GetEnvironmentVariable("MOXYGEN_SHARED_TRIGGER_ROWS") == "1";

    private static void Isolate(Row row, string operation)
    {
        if (Shared || operation is not ("insert" or "update") || !ReferenceEquals(row.View, row.Record) || row.Record.ApiName?.EndsWith("__e", StringComparison.OrdinalIgnoreCase) == true) return;
        row.View = row.Record.CopyRecord();
        row.Baseline = row.View.CopyRecord();
    }

    private static void Hold(Row row, string field)
    {
        if (Shared || SoqlCompat.Same(field, "Id")) return;
        row.Held ??= new Dictionary<string, (bool, object)>(StringComparer.OrdinalIgnoreCase);
        if (!row.Held.ContainsKey(field)) row.Held[field] = (row.Record.isSet(field), row.Record.GetStoredField(field));
    }

    private static void Release(Row row)
    {
        if (row.Held == null) return;
        foreach (var (field, (had, value)) in row.Held)
            if (had) row.Record.PutInternal(field, value); else row.Record.DropField(field);
        row.Held = null;
    }
}

public partial class DmlException
{
    internal bool HasDmlErrors => dmlErrors.Count > 0;
    internal IEnumerable<(int Index, string Id, Database.Error Error)> DmlErrors => dmlErrors;
}

public partial class SObject
{
    // Errors added outside a trigger stay on the record and do not stop DML.
    private List<Database.Error> strayErrors;

    private bool AddStray(Database.Error error)
    {
        if (TriggerDispatcher.Current != null || CorpusApiRuntime.IsDeletedHandler == null) return false;
        Keep(strayErrors ??= new(), error);
        return true;
    }

    internal List<Database.Error> SetAsideErrors()
    {
        if (!hasErrors()) return null;
        var kept = getErrors();
        clearErrors();
        return kept;
    }

    internal void PutBackErrors(List<Database.Error> kept) => (strayErrors ??= new()).InsertRange(0, kept);
}
