namespace Apex.System;

// Runs one DML statement through validation and triggers in chunks of 200,
// with per-row results when allOrNone is false.
public static partial class TriggerDispatcher
{
    private const int ChunkSize = 200;

    private sealed class Row
    {
        public int Index;
        public SObject Record;
        public string Operation;
        public SObject Old;
        public SObject View;
        public SObject Baseline;
        public List<Database.Error> Errors;
        public Database.SaveResult Result;
    }

    private static List<T> Execute<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new() =>
        EventBusRuntime.Capture(records, operation, () => ExecuteCore(records, allOrNone, operation, handler));

    private static List<T> ExecuteCore<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new()
    {
        if (records == null) return handler(records, allOrNone);
        if (operation != "insert") CheckDuplicateIds(records);
        CheckSelfReference(records, operation);

        var relevant = operation == "upsert" ? HasRelevant(records, "insert") || HasRelevant(records, "update") : HasRelevant(records, operation);
        relevant = relevant || HasRollupTriggers(records);
        relevant = relevant || (operation is "insert" or "update" or "upsert" && DuplicateRuleRuntime.HasRules(records));
        relevant = relevant | (operation is "insert" or "update" or "upsert" && AssignmentRuleRuntime.Requested(records));
        if (!relevant) return Save(records, allOrNone, operation, handler);

        var savepoint = LocalDatabase.SetSavepointHandler?.Invoke();
        var unsaved = Unsaved(records, operation);
        try
        {
            var results = new List<T>();
            var size = records.Any(r => r?.ApiName?.EndsWith("__e", StringComparison.OrdinalIgnoreCase) == true) ? 2000 : ChunkSize;
            // A live org runs delete and undelete triggers once for the whole statement.
            if (operation is "delete" or "undelete") size = int.MaxValue;
            for (var start = 0; start < records.Count; start += size)
            {
                var rows = records.Skip(start).Take(size).Select((record, i) => new Row
                {
                    Index = start + i,
                    Record = record,
                    Operation = operation == "upsert" ? (record?.Id == null ? "insert" : "update") : operation
                }).ToArray();
                RunGroups(rows, allOrNone, operation, handler);
                foreach (var row in rows)
                {
                    results.add(row.Errors != null
                        ? new T { success = false, errors = row.Errors, id = row.Operation == "insert" ? null : row.Record.Id?.ToString() }
                        : (T)row.Result);
                }
            }

            return results;
        }
        catch
        {
            Rollback(savepoint);
            foreach (var r in unsaved) r.DropField("Id");
            throw;
        }
    }

    private static List<T> Save<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new() =>
        operation is "insert" or "update" or "upsert" && ValidationRuleRuntime.HasRules(records)
            ? new ValidationRuleRuntime.Batch(records, operation).Save(records, allOrNone, handler)
            : handler(records, allOrNone);

    private static void RunChunk<T>(Row[] rows, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> handler) where T : Database.SaveResult, new()
    {
        var originals = allOrNone ? null : rows.Select(r => r.Record?.CopyRecord()).ToArray();
        var savepoint = allOrNone ? null : LocalDatabase.SetSavepointHandler?.Invoke();
        while (true)
        {
            var active = rows.Where(r => r.Errors == null).ToArray();
            if (active.Length == 0) return;

            var batch = new List<SObject>(active.Select(r => r.Record));
            var validation = operation is "insert" or "update" or "upsert" && ValidationRuleRuntime.HasRules(batch)
                ? new ValidationRuleRuntime.Batch(batch, operation) : null;
            foreach (var row in active)
            {
                row.Old = row.Operation is "update" or "delete" ? SnapshotOld(row.Record) : null;
                ApplyRollupPrior(row);
            }

            FirePhase(Live(active, operation), "before");
            var refused = CollectErrors(active, allOrNone, operation);

            var ready = active.Where(r => r.Errors == null).ToArray();
            var list = new List<SObject>(ready.Select(r => r.Record));
            if (ready.Length < active.Length && validation != null) validation = new ValidationRuleRuntime.Batch(list, operation);
            var saved = list.Count == 0 ? new List<T>() : validation != null ? validation.Save(list, allOrNone, handler) : handler(list, allOrNone);
            for (var i = 0; i < ready.Length; i++) ready[i].Result = saved[i];

            var succeeded = ready.Where(r => r.Record != null && r.Result != null && r.Result.isSuccess()).ToArray();
            if (operation is "insert" or "update" or "upsert" && CheckDuplicates(succeeded, allOrNone, operation))
            {
                Rollback(savepoint);
                for (var i = 0; i < rows.Length; i++)
                {
                    if (rows[i].Record != null) rows[i].Record.RestoreFields(originals[i]);
                }
                continue;
            }
            var rollups = RecalculateRollups(succeeded);
            FirePhase(succeeded, "after");
            var rejected = CollectErrors(succeeded, allOrNone, operation) | RetryBefore(refused, active, succeeded);
            if (!rejected)
            {
                if (operation is "insert" or "update" or "upsert") RunAssignmentRules(succeeded, allOrNone);
                FireRollupUpdates(rollups, allOrNone);
                rejected = CollectErrors(succeeded, allOrNone, operation);
            }

            if (!rejected) return;

            // Salesforce rolls back the chunk and retries the rows that passed.
            Rollback(savepoint);
            for (var i = 0; i < rows.Length; i++)
            {
                if (rows[i].Record != null) rows[i].Record.RestoreFields(originals[i]);
            }
        }
    }

    // Duplicate rules run after validation and before after-save triggers.
    private static bool CheckDuplicates(Row[] rows, bool allOrNone, string operation)
    {
        if (!DuplicateRuleRuntime.HasRules(rows.Select(r => r.Record))) return false;
        var pending = rows.Select(r => new DuplicateRuleRuntime.Pending
        {
            Record = r.Record, Old = r.Old, Id = r.Record.Id ?? r.Result.getId(), Update = r.Operation == "update"
        }).ToArray();
        if (!DuplicateRuleRuntime.Enforce(pending))
        {
            DuplicateRuleRuntime.Report(pending);
            return false;
        }

        DmlException exception = null;
        for (var i = 0; i < rows.Length; i++)
        {
            var error = pending[i].Error;
            if (error == null) continue;
            var row = rows[i];
            if (allOrNone)
            {
                exception ??= new DmlException(DmlMessage(operation, row.Index, ErrorId(row), error));
                exception.AddDmlError(row.Index, ErrorId(row), error);
                continue;
            }
            row.Errors = new List<Database.Error> { error };
        }
        if (exception != null) throw exception;
        return true;
    }

    private static bool CollectErrors(Row[] rows, bool allOrNone, string operation)
    {
        var failed = rows.Where(r => r.Record != null && r.Record.hasErrors()).ToArray();
        if (failed.Length == 0) return false;
        if (allOrNone)
        {
            var exception = new DmlException(DmlMessage(operation, failed[0].Index, ErrorId(failed[0]), failed[0].Record.getErrors()[0]));
            foreach (var row in failed)
            {
                foreach (var error in row.Record.getErrors()) exception.AddDmlError(row.Index, ErrorId(row), error);
                // The errors now live on the exception, so a retry of the same record starts clean.
                row.Record.clearErrors();
            }

            throw exception;
        }

        foreach (var row in failed)
        {
            row.Errors = row.Record.getErrors();
            row.Record.clearErrors();
            if (row.Operation == "insert") row.Record.DropField("Id");
        }

        return true;
    }

    private static string ErrorId(Row row) => row.Operation == "insert" ? null : row.Record.Id?.ToString();

    internal static string DmlMessage(string operation, int index, string id, Database.Error error) =>
        char.ToUpperInvariant(operation[0]) + operation.Substring(1) + " failed. First exception on row " + index +
        (id == null ? "" : " with id " + id) + "; first error: " + error.statusCode + ", " + error.message +
        ": [" + string.Join(", ", error.getFields()) + "]";

    internal static DmlException DmlFailure(string operation, int index, string id, Database.Error error)
    {
        var exception = new DmlException(DmlMessage(operation, index, id, error));
        exception.AddDmlError(index, id, error);
        return exception;
    }

    private static void CheckDuplicateIds(List<SObject> records)
    {
        if (records.Count < 2) return;
        var seen = new HashSet<ID>();
        for (var i = 0; i < records.Count; i++)
        {
            var id = records[i]?.Id;
            if (id != null && !seen.Add(id)) throw new ListException("Duplicate id in list: " + id);
        }
    }

    private static SObject SnapshotOld(SObject record)
    {
        if (record == null) return null;
        var stored = Find(record.Id);
        return (stored ?? record).CopyRecord();
    }

    internal static SObject Find(ID id)
    {
        if (id == null) return null;
        try { return LocalDatabase.GetById(id); }
        catch (global::System.Exception) { return null; }
    }

    private static void FirePhase(Row[] rows, string timing)
    {
        var folding = Limits.Unfold();
        try { FireEach(rows, timing); }
        finally { Limits.Refold(folding); }
    }

    private static void FireEach(Row[] rows, string timing)
    {
        foreach (var operation in new[] { "insert", "update", "delete", "undelete" })
        {
            if (operation == "undelete" && timing == "before") continue;
            var phase = rows.Where(r => r.Operation == operation && r.Record != null).ToArray();
            if (phase.Length == 0) continue;

            var records = new List<SObject>(phase.Select(r => r.Record));
            var olds = operation is "update" or "delete" ? new List<SObject>(phase.Select(r => r.Old)) : null;
            if (timing == "before") FlowRuntime.Fire(records, timing, operation, olds);
            foreach (var group in phase.GroupBy(r => r.Record.ApiName, StringComparer.OrdinalIgnoreCase))
            {
                var matches = Registrations.Where(t =>
                    string.Equals(t.SObjectName, group.Key, StringComparison.OrdinalIgnoreCase) &&
                    t.Events.Contains(timing + " " + operation)).ToArray();
                if (matches.Length > 0) FireGroup(group.ToArray(), matches, timing, operation);
            }

            if (timing == "after") { ApprovalRuntime.FireWorkflow(records, operation, olds); FlowRuntime.Fire(records, timing, operation, olds); }
        }
    }

    private static void FireGroup(Row[] rows, TriggerRegistration[] matches, string timing, string operation)
    {
        var after = timing == "after";
        if (Frames.Count >= MaxDepth)
        {
            throw DmlFailure(operation, rows[0].Index, ErrorId(rows[0]), new Database.Error
            {
                statusCode = StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY,
                message = matches[0].Name + ": maximum trigger depth exceeded"
            });
        }

        foreach (var row in rows)
        {
            row.Baseline = null;
            if (operation == "delete") row.View = row.Old = after ? MergeTriggers.AfterDelete(row.Old) : row.Old;
            else if (after)
            {
                var stored = Find(row.Record.Id ?? row.Result?.getId());
                row.View = (stored ?? row.Record).CopyRecord();
            }
            else if (operation == "update" && Find(row.Record.Id) != null)
            {
                row.View = Merge(row.Record, row.Old);
                Wide4DValues.TaskClosed(row.View);
                if (StandardRecordDefaults.Handles(row.View)) StandardRecordDefaults.Derive(row.View, row.Record, false);
                row.Baseline = row.View.CopyRecord();
            }
            else if (operation == "insert" && (StandardRecordDefaults.Handles(row.Record) || row.Record.GetStoredField("OwnerId") == null && FormulaRuntime.FlowField(row.Record.ApiName, "OwnerId") != null))
            {
                // Salesforce assigns the default owner and standard defaults before triggers run.
                row.View = row.Record.CopyRecord();
                if (row.Record.GetStoredField("OwnerId") == null && FormulaRuntime.FlowField(row.Record.ApiName, "OwnerId") != null) row.View.PutInternal("OwnerId", UserInfo.getUserId());
                StandardRecordDefaults.Defaults(row.View);
                if (StandardRecordDefaults.Handles(row.View)) StandardRecordDefaults.Derive(row.View, row.Record, true);
                Wide4DValues.TaskClosed(row.View);
                row.Baseline = row.View.CopyRecord();
            }
            else row.View = row.Record;

            if (after || operation == "delete") row.View.FreezeForTrigger();
            row.Old?.FreezeForTrigger();
        }

        var news = operation == "delete" ? null : new List<SObject>(rows.Select(r => r.View));
        var olds = operation is "update" or "delete" ? new List<SObject>(rows.Select(r => r.Old)) : null;
        Frames.Push(new TriggerFrame
        {
            IsBefore = !after,
            IsAfter = after,
            IsInsert = operation == "insert",
            IsUpdate = operation == "update",
            IsDelete = operation == "delete",
            IsUndelete = operation == "undelete",
            NewRecords = news,
            OldRecords = olds,
            NewMap = BuildMap(!after && operation == "insert" ? null : news),
            OldMap = BuildMap(olds)
        });

        PrepareFrame(rows, timing, operation, matches[0].Name);
        try
        {
            foreach (var match in matches)
            {
                try { SharingRuntime.InTrigger(match.Body); }
                catch (global::System.Exception error) when ((error is FinalException || Wide10MCompat.Modified(error) || ApexExceptions.Matches<Exception>(error)) && error is not (LimitException or AssertException))
                {
                    var apex = ApexExceptions.Map(error);
                    var failure = new Database.Error
                    {
                        statusCode = StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY,
                        message = match.Name + ": execution of " + (after ? "After" : "Before") + char.ToUpperInvariant(operation[0]) + operation.Substring(1) +
                            "\n\ncaused by: " + apex.getTypeName() + ": " + apex.getMessage()
                    };
                    var id = ErrorId(rows[0]);
                    var wrapped = new DmlException(DmlMessage(operation, rows[0].Index, id, failure), error);
                    wrapped.AddDmlError(rows[0].Index, id, failure);
                    throw wrapped;
                }
            }
        }
        finally
        {
            EndFrame();
            Frames.Pop();
            foreach (var row in rows)
            {
                if (row.Baseline != null)
                {
                    foreach (var pair in row.View.RawFields)
                    {
                        if (!row.Baseline.isSet(pair.Key) || !Equals(row.Baseline.GetStoredField(pair.Key), row.View.GetStoredField(pair.Key)))
                        {
                            row.Record.PutInternal(pair.Key, pair.Value);
                        }
                    }
                }

                row.View.CopyErrorsTo(row.Record);
                if (row.Old != null && !ReferenceEquals(row.Old, row.View)) row.Old.CopyErrorsTo(row.Record);
            }
        }
    }

    private static SObject Merge(SObject incoming, SObject stored)
    {
        var merged = stored.CopyRecord();
        var fields = SchemaCatalog.Contains(incoming.ApiName) ? SchemaCatalog.GetType(incoming.ApiName).getDescribe().fields.getMap() : null;
        foreach (var pair in incoming.RawFields)
        {
            if (string.Equals(pair.Key, "Id", StringComparison.OrdinalIgnoreCase)) continue;
            var describe = fields?.get(pair.Key)?.getDescribe();
            if (describe != null && !describe.InternalUpdateable && merged.isSet(pair.Key)) continue;
            merged.put(pair.Key, pair.Value);
        }

        return merged;
    }

    private static Map<ID, SObject> BuildMap(List<SObject> records)
    {
        if (records == null) return null;
        var map = new Map<ID, SObject> { TypedValues = true };
        foreach (var record in records)
        {
            if (record?.Id != null) map.put(record.Id, record);
        }

        return map;
    }
}
