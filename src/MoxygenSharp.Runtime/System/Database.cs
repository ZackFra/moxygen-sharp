namespace Apex.System;

public static class LocalDatabase
{
    public static Func<string, Map<string, object>, List<SObject>> QueryHandler { get; set; }
    public static Func<string, Map<string, object>, int> CountHandler { get; set; }
    public static Func<string, Map<string, object>, List<AggregateResult>> AggregateHandler { get; set; }
    public static Func<List<SObject>, bool, List<Database.SaveResult>> InsertHandler { get; set; }
    public static Func<List<SObject>, bool, List<Database.SaveResult>> UpdateHandler { get; set; }
    public static Func<List<SObject>, bool, List<Database.UpsertResult>> UpsertHandler { get; set; }
    public static Func<List<SObject>, bool, List<Database.DeleteResult>> DeleteHandler { get; set; }
    public static Func<List<SObject>, bool, List<Database.UndeleteResult>> UndeleteHandler { get; set; }
    public static Func<ID, SObject> GetByIdHandler { get; set; }
    public static Func<Savepoint> SetSavepointHandler { get; set; }
    public static Action<Savepoint> RollbackHandler { get; set; }
    public static Action<ID, Datetime> SetCreatedDateHandler { get; set; }
    public static Action SeedStandardPricebookHandler { get; set; }

    public static Action<SObject> StoreHandler { get; set; }
    public static Action<ID> RemoveHandler { get; set; }
    public static Func<string, IEnumerable<SObject>> AllHandler { get; set; }

    public static SObject GetById(ID id) => GetByIdHandler?.Invoke(id);
}

public class QueryRows : List<SObject>
{
    internal string QueriedType;
    public QueryRows() { }
    public QueryRows(IEnumerable<SObject> items) : base(items) { }

    public static implicit operator List<AggregateResult>(QueryRows rows)
    {
        var result = new List<AggregateResult>();
        if (rows == null)
        {
            return result;
        }

        foreach (var row in rows)
        {
            var aggregate = new AggregateResult { Complete = row?.CompleteAggregate == true, Columns = row?.Columns };
            if (row != null)
            {
                foreach (var field in row.getPopulatedFieldsAsMap())
                {
                    aggregate.put(field.Key, field.Value);
                }
            }

            result.add(aggregate);
        }

        return result;
    }
}

public partial class Database
{
    public static QueryRows query(string query) => queryWithBinds(query, new Map<string, object>(), Apex.System.System.AccessLevel.SYSTEM_MODE);
    public static QueryRows query(string query, Apex.System.System.AccessLevel accessLevel) => queryWithBinds(query, new Map<string, object>(), accessLevel);
    public static QueryRows queryWithBinds(string query, Map<string, object> binds, Apex.System.System.AccessLevel accessLevel)
    {
        if (query == null) throw new NullPointerException("Argument 1 cannot be null");
        SoqlCompat.ValidateOffset(query);
        if (LocalDatabase.QueryHandler == null) throw new QueryException("Moxygen in-memory database is not initialized");
        using var sharing = SharingRuntime.Enter(query, accessLevel);
        query = SecurityEnforcement.Prepare(SoqlWide3.Space(query), accessLevel);
        var unbound = ApexBoxing.UnboxBinds(binds) ?? new Map<string, object>();
        List<SObject> rows;
        try { rows = SharingRuntime.Query(Wide21BAccess.Wrap(Wide13BSoql.Wrap(Wide12BSoql.Wrap(LocalDatabase.QueryHandler))), query, unbound, accessLevel) ?? new List<SObject>(); }
        catch (global::System.Exception e) when (e.GetType().Name == "ParsingException" && Wide9CCompat.NotSelect(query) is { } token) { throw new QueryException("unexpected token: '" + token + "'"); }
        catch (global::System.Exception e) when (e.GetType().Name == "ParsingException" && (Wide4ECompat.Malformed(query) || Wide9BCompat.DoubledOperator(query))) { throw new QueryException(e.Message); }
        catch (global::System.Exception e) when (LocalDatabase.AggregateHandler != null && e.Message.Contains("Only record queries are supported"))
        {
            var aggregates = new QueryRows();
            foreach (var row in aggregateQueryWithBinds(query, binds)) aggregates.add(row);
            return aggregates;
        }
        ConfigCompat.RecordQuery(query, rows.size() + (query.Contains('(') && !Limits.InLocator ? rows.Sum(r => r?.ChildRowCount() ?? 0) : 0));
        ActivityAccountRuntime.ApplyQuery(rows);
        FormulaRuntime.Apply(rows);
        BusinessHoursRuntime.ApplyNextOccurrence(rows);
        SObject.MarkQueried(query, rows);
        SObject.OrderQueried(query, rows);
        foreach (var row in rows) { row?.ScaleMetadataNumbers(); row?.KeepRelatedLive(); }
        return new QueryRows(rows) { QueriedType = rows.size() == 0 ? SoqlCompat.Parse(query)?.From : null };
    }

    public static List<AggregateResult> aggregateQuery(string query) => aggregateQueryWithBinds(query, new Map<string, object>());

    public static List<AggregateResult> aggregateQueryWithBinds(string query, Map<string, object> binds)
    {
        if (LocalDatabase.AggregateHandler == null) throw new QueryException("Moxygen in-memory database is not initialized");
        SoqlCompat.ValidateOffset(query);
        using var sharing = SharingRuntime.Enter(query, Apex.System.System.AccessLevel.SYSTEM_MODE);
        query = SecurityEnforcement.Strip(query);
        var rows = SharingRuntime.Query(LocalDatabase.AggregateHandler, query, ApexBoxing.UnboxBinds(binds) ?? new Map<string, object>(), Apex.System.System.AccessLevel.SYSTEM_MODE) ?? new List<AggregateResult>();
        ConfigCompat.RecordQuery(query, rows.size(), false);
        return rows;
    }

    public static int countQuery(string query)
    {
        EventBusRuntime.CheckQueryable(query);
        using var sharing = SharingRuntime.Enter(query, Apex.System.System.AccessLevel.SYSTEM_MODE);
        query = SecurityEnforcement.Strip(query);
        var count = LocalDatabase.CountHandler != null ? SharingRuntime.Query(LocalDatabase.CountHandler, query, new Map<string, object>(), Apex.System.System.AccessLevel.SYSTEM_MODE) : Database.query(query).size();
        if (LocalDatabase.CountHandler != null)
        {
            ConfigCompat.RecordQuery(query, 1, false);
        }

        return count;
    }
    public static int countQuery(string query, Apex.System.System.AccessLevel accessLevel)
    {
        using var sharing = SharingRuntime.Enter(query, accessLevel);
        return countQuery(SecurityEnforcement.Prepare(query, accessLevel));
    }
    public static int countQueryWithBinds(string query, Map<string, object> binds, Apex.System.System.AccessLevel accessLevel)
    {
        EventBusRuntime.CheckQueryable(query);
        query = SecurityEnforcement.Prepare(query, accessLevel);
        var count = LocalDatabase.CountHandler != null ? SharingRuntime.Query(LocalDatabase.CountHandler, query, ApexBoxing.UnboxBinds(binds) ?? new Map<string, object>(), accessLevel) : Database.queryWithBinds(query, binds, accessLevel).size();
        if (LocalDatabase.CountHandler != null)
        {
            ConfigCompat.RecordQuery(query, 1, false);
        }

        return count;
    }

    public static SaveResult insert(SObject record) => insert(record, AllOrNone(record, true));
    public static SaveResult insert(SObject record, bool allOrNone) { EventBusRuntime.CheckInsert(record); return insert(Wide22BDml.Single(record), allOrNone).get(0); }
    public static SaveResult insert(SObject record, DMLOptions options)
    {
        Wide22BDml.Required(options);
        ApplyOptions(record, options);
        return insert(record, options != null ? options.OptAllOrNone ?? false : AllOrNone(record, true));
    }
    public static List<SaveResult> insert(List<SObject> records) => insert(records, true);
    public static List<SaveResult> insert(List<SObject> records, bool allOrNone)
    {
        Wide22BDml.NoNulls(records);
        try { return Wide16BDml.Keep(records, () => InsertAll(records, allOrNone)); }
        catch (DmlException e) when (e.TagRows(records)) { throw; }
    }

    private static List<SaveResult> InsertAll(List<SObject> records, bool allOrNone)
    {
        if (EventBusRuntime.InsertSkippingEvents(records, kept => InsertAll(kept, allOrNone)) is { } mixed) return mixed;
        if (records == null || records.Count > 0) Limits.recordDml(records?.size() ?? 0);
        DmlErrors.CheckInsert(records, allOrNone);
        SetupReferences.CheckInsert(records, allOrNone);
        return SaveHolidays(records, allOrNone, updating: false, (ready, flag) =>
        {
            if (RelationshipAccess.InsertInChunks(ready, flag) is { } chunked) return chunked;
            return RelationshipAccess.WithParents(ready, flag, "insert", ok =>
            {
                ActivityAccountRuntime.Prepare(ok);
                return InsertMembers(ok, flag);
            });
        });
    }
    internal static List<SaveResult> InsertChunk(List<SObject> records, bool allOrNone) => TriggerDispatcher.Insert(records, allOrNone, InsertActivities);

    public static List<SaveResult> insert(List<SObject> records, DMLOptions options)
    {
        Wide22BDml.Required(options);
        ApplyOptions(records, options);
        return insert(records, options == null || (options.OptAllOrNone ?? false));
    }

    public static SaveResult update(SObject record) => update(record, AllOrNone(record, true));
    public static SaveResult update(SObject record, bool allOrNone) => update(Wide22BDml.Single(record), allOrNone).get(0);
    public static SaveResult update(SObject record, DMLOptions options)
    {
        Wide22BDml.Required(options);
        ApplyOptions(record, options);
        return update(record, options != null ? options.OptAllOrNone ?? false : AllOrNone(record, true));
    }
    public static List<SaveResult> update(List<SObject> records) => update(records, true);
    public static List<SaveResult> update(List<SObject> records, bool allOrNone) => Wide16BDml.Keep(records, () => UpdateAll(records, allOrNone));

    private static List<SaveResult> UpdateAll(List<SObject> records, bool allOrNone)
    {
        Wide22BDml.NoNulls(records);
        if (records == null || records.Count > 0) Limits.recordDml(records?.size() ?? 0);
        DmlErrors.CheckUpdate(records, allOrNone);
        if (!allOrNone && records != null && CorpusApiRuntime.IsDeletedHandler != null)
        {
            var missing = records.Select(r => r != null && (r.Id == null || UnknownRow(r))).ToArray();
            if (missing.Contains(true))
            {
                var kept = new List<SObject>(records.Where((r, i) => !missing[i]));
                var saved = kept.Count == 0 ? new List<SaveResult>() : DmlErrors.Run("Update", kept, () => UpdateWithoutLimits(kept, false));
                var merged = new List<SaveResult>();
                var cursor = 0;
                for (var i = 0; i < missing.Length; i++)
                {
                    if (!missing[i]) { merged.add(saved.get(cursor++)); continue; }
                    var failed = new SaveResult { success = false };
                    failed.errors.add(MissingRow(records[i]));
                    merged.add(failed);
                }
                return KeepFailedIds(records, merged);
            }
        }
        var results = DmlErrors.Run("Update", records, () => UpdateWithoutLimits(records, allOrNone));
        return allOrNone ? results : KeepFailedIds(records, results);
    }
    internal static List<SaveResult> UpdateWithoutLimits(List<SObject> records, bool allOrNone)
    {
        return SaveHolidays(records, allOrNone, updating: true, (ready, flag) =>
        {
            return RelationshipAccess.WithParents(ready, flag, "update", ok =>
            {
                ActivityAccountRuntime.Prepare(ok);
                return TriggerDispatcher.Update(ok, flag, UpdateActivities);
            });
        });
    }
    public static List<SaveResult> update(List<SObject> records, DMLOptions options)
    {
        Wide22BDml.Required(options);
        ApplyOptions(records, options);
        return update(records, options == null || (options.OptAllOrNone ?? false));
    }

    public static UpsertResult upsert(SObject record) => upsert(Wide22BDml.Single(record), true).get(0);
    public static UpsertResult upsert(SObject record, string externalIdField) => upsert(Wide22BDml.Single(record), externalIdField, true).get(0);
    public static List<UpsertResult> upsert(List<SObject> records, string externalIdField, bool allOrNone)
    {
        Wide22BDml.NoNulls(records);
        if (records != null && !string.IsNullOrWhiteSpace(externalIdField))
        {
            var field = externalIdField.Substring(externalIdField.LastIndexOf('.') + 1);
            if (!string.Equals(field, "Id", StringComparison.OrdinalIgnoreCase))
            {
                if (UpsertByKey(records, field, allOrNone) is { } keyed) return keyed;
                var missing = new bool[records.Count];
                var any = false;
                for (var i = 0; i < records.Count; i++)
                {
                    var record = records[i];
                    if (record != null && record.Id != null && record.isSet(field) && record.Peek(field) == null)
                    {
                        if (allOrNone) throw new DmlException("Upsert failed. First exception on row " + i + "; first error: MISSING_ARGUMENT, " + field + " not specified: []");
                        missing[i] = any = true;
                        continue;
                    }
                    ResolveExternalId(record, field);
                }

                if (any)
                {
                    var kept = new List<SObject>(records.Where((_, i) => !missing[i]));
                    var saved = upsert(kept, false);
                    if (kept.Count == 0) Limits.recordDml(records.Count); else Limits.AddDmlRows(records.Count - kept.Count);
                    var merged = new List<UpsertResult>();
                    var cursor = 0;
                    for (var i = 0; i < records.Count; i++)
                    {
                        if (!missing[i]) { merged.add(saved.get(cursor++)); continue; }
                        var failed = new UpsertResult { success = false };
                        failed.errors.add(new Error { statusCode = "MISSING_ARGUMENT", message = field + " not specified" });
                        merged.add(failed);
                    }
                    return merged;
                }
            }
        }

        return upsert(records, allOrNone);
    }

    // Matching an external id is part of the DML call and uses no SOQL limit.
    private static void ResolveExternalId(SObject record, string field)
    {
        if (record == null || record.Id != null || record.Peek(field) == null || LocalDatabase.QueryHandler == null)
        {
            return;
        }

        var value = Convert.ToString(record.Peek(field), global::System.Globalization.CultureInfo.InvariantCulture)?.Replace("'", "\\'");
        var existing = LocalDatabase.QueryHandler("SELECT Id FROM " + record.ApiName + " WHERE " + field + " = '" + value + "' LIMIT 1", new Map<string, object>());
        if (existing != null && existing.size() > 0)
        {
            record.Id = existing.get(0).Id;
        }
    }
    public static List<UpsertResult> upsert(List<SObject> records) => upsert(records, true);
    public static List<UpsertResult> upsert(List<SObject> records, bool allOrNone)
    {
        Wide22BDml.NoNulls(records);
        try { return Wide16BDml.Keep(records, () => UpsertAll(records, allOrNone)); }
        catch (DmlException e) when (e.TagRows(records)) { throw; }
    }

    private static List<UpsertResult> UpsertAll(List<SObject> records, bool allOrNone)
    {
        if (records == null || records.Count > 0) Limits.recordDml(records?.size() ?? 0);
        if (records != null)
        {
            foreach (var record in records)
            {
                var failure = BusinessHoursRuntime.ValidateHoliday(record, record?.Id != null);
                if (failure != null && allOrNone)
                {
                    throw new DmlException(failure);
                }
            }
        }

        return RelationshipAccess.WithParents(records, allOrNone, "upsert", ok =>
        {
            ActivityAccountRuntime.Prepare(ok);
            return UpsertRows(ok, allOrNone);
        });
    }
    public static UpsertResult upsert(SObject record, bool allOrNone) => upsert(Wide22BDml.Single(record), allOrNone).get(0);
    public static UpsertResult upsert(SObject record, SObjectField field) => upsert(record, field, true);
    public static UpsertResult upsert(SObject record, SObjectField field, bool allOrNone) => upsert(Wide22BDml.Single(record), field, allOrNone).get(0);
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field) => upsert(records, field, true);
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field, bool allOrNone) =>
        upsert(records ?? new List<SObject>(), Wide22BDml.UpsertKey(records, field), allOrNone);

    public static UndeleteResult undelete(SObject record) => undelete(record, true);
    public static UndeleteResult undelete(ID id) => undelete(id, true);
    public static List<UndeleteResult> undelete(List<ID> ids) => undelete(ids, true);
    public static List<DeleteResult> delete(List<ID> ids) => delete(ids, true);

    public static DeleteResult delete(SObject record) => delete(record, true);
    public static DeleteResult delete(SObject record, bool allOrNone) => delete(Wide22BDml.Single(record), allOrNone).get(0);
    public static DeleteResult delete(ID id) => delete(id, true);
    public static DeleteResult delete(ID id, bool allOrNone)
    {
        var record = LocalDatabase.GetById(id);
        if (record == null && id != null && !allOrNone && DeleteKnown(new List<ID> { id }, new List<SObject> { null }) is { } failed)
        {
            failed[0].id = id.ToString();
            return failed[0];
        }
        if (record == null && id != null && allOrNone) return DeleteIds(new List<ID> { id }, true, System.AccessLevel.SYSTEM_MODE).get(0);
        return delete(record, allOrNone);
    }
    public static List<DeleteResult> delete(List<SObject> records) => delete(records, true);
    public static List<DeleteResult> delete(List<SObject> records, bool allOrNone) => DeleteRecords(records, allOrNone, false);
    private static List<DeleteResult> DeleteRecords(List<SObject> records, bool allOrNone, bool byId)
    {
        if (records == null || records.Count > 0) Limits.recordDml(records?.size() ?? 0);
        if (!byId) Wide22BDml.RequireIds(records, true);
        DmlErrors.CheckDelete(records, allOrNone);
        var deleted = DeleteOrdered(records, allOrNone, byId);
        return allOrNone ? deleted : Wide22BDml.Shape(records, deleted, true);
    }

    public static UndeleteResult undelete(SObject record, bool allOrNone) => undelete(Wide22BDml.Single(record), allOrNone).get(0);
    public static List<UndeleteResult> undelete(List<SObject> records) => undelete(records, true);
    public static List<UndeleteResult> undelete(List<SObject> records, bool allOrNone)
    {
        if (records == null || records.Count > 0) Limits.recordDml(records?.size() ?? 0);
        Wide22BDml.RequireIds(records, false);
        var restored = UndeleteChecked(records, allOrNone);
        return allOrNone ? restored : Wide22BDml.Shape(records, restored, false);
    }
    public static UndeleteResult undelete(ID id, bool allOrNone) => undelete(new List<ID> { id }, allOrNone).get(0);
    public static List<UndeleteResult> undelete(List<ID> ids, bool allOrNone)
    {
        var records = new List<SObject>();
        foreach (var id in ids) records.add(LocalDatabase.GetById(id) is { ApiName: "CaseComment" } ? throw new TypeException("Invalid id: " + id) : LocalDatabase.GetById(id));
        if (!allOrNone && UndeleteKnown(ids, records) is { } partial) return partial;
        if (allOrNone && AnyUnknown(ids, records)) return UndeleteIds(ids, true, System.AccessLevel.SYSTEM_MODE);
        if (records == null || records.Count > 0) Limits.recordDml(records?.size() ?? 0);
        return UndeleteChecked(records, allOrNone);
    }
    public static List<DeleteResult> delete(List<ID> ids, bool allOrNone)
    {
        var records = new List<SObject>();
        foreach (var id in ids) records.add(LocalDatabase.GetById(id));
        if (!allOrNone && DeleteKnown(ids, records) is { } partial) return partial;
        if (allOrNone && AnyUnknown(ids, records)) return DeleteIds(ids, true, System.AccessLevel.SYSTEM_MODE);
        return DeleteRecords(records, allOrNone, true);
    }

    public partial class Error
    {
        public string message { get; set; }
        public string statusCode { get; set; }
        public string getMessage() => message;
        public List<string> fields { get; set; } = new();
        internal void AddField(string field) => (fields ??= new List<string>()).add(field);
        public List<string> getFields() => fields == null ? new() : new List<string>(fields);
        public string getStatusCode() => statusCode;
    }

    public partial class SaveResult
    {
        public bool success { get; set; }
        public string id { get; set; }
        public List<Error> errors { get; set; } = new();
        public bool isSuccess() => success;
        public ID getId() => string.IsNullOrEmpty(id) ? null : ID.valueOf(id);
        public List<Error> getErrors() => errors ?? new List<Error>();
    }

    public partial class UpsertResult : SaveResult
    {
        public bool created { get; set; }
        public bool isCreated() => created;
    }

    public class DeleteResult : SaveResult { }
    public class UndeleteResult : SaveResult { }

    public partial class MergeResult
    {
        public bool success { get; set; } = true;
        public bool isSuccess() => success;
        public ID getId() => mergedId;
        public ID mergedId { get; set; }
        public ID id { get => mergedId; set => mergedId = value; }
        public List<string> updatedRelatedIds { get; set; } = new();
        public List<string> mergedRecordIds { get; set; } = new();
        public List<Error> errors { get; set; } = new();
        public List<ID> getUpdatedRelatedIds() => new((updatedRelatedIds ?? new()).Select(ID.valueOf));
        public List<ID> getMergedRecordIds() => new((mergedRecordIds ?? new()).Select(ID.valueOf));
        public List<Error> getErrors() => errors ?? new List<Error>();
    }

    public static MergeResult merge(SObject master, SObject duplicate) => merge(master, new List<SObject> { duplicate }, true).get(0);
    public static MergeResult merge(SObject master, ID duplicateId) => merge(master, LocalDatabase.GetById(duplicateId));
    public static MergeResult merge(SObject master, SObject duplicate, bool allOrNone) => merge(master, new List<SObject> { duplicate }, allOrNone).get(0);
    public static MergeResult merge(SObject master, ID duplicateId, bool allOrNone) => LocalDatabase.GetById(duplicateId) is null && UnknownMerge(master, duplicateId, allOrNone) is { } failed ? failed : merge(master, LocalDatabase.GetById(duplicateId), allOrNone);
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates) => merge(master, duplicates, true);
    public static List<MergeResult> merge(SObject master, List<ID> duplicateIds) => merge(master, duplicateIds, true);
    public static List<MergeResult> merge(SObject master, List<ID> duplicateIds, bool allOrNone) => merge(master, new List<SObject>(duplicateIds.Select(LocalDatabase.GetById)), allOrNone);
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates, bool allOrNone)
    {
        if (master == null || duplicates == null) return new List<MergeResult>();
        // A merge counts as one DML statement on one row.
        return Wide6ECompat.OneMerge(Limits.AsMergeDml(() => MergeChecked(master, duplicates, allOrNone)));
    }

    private static List<MergeResult> MergeEach(SObject master, List<SObject> duplicates, bool allOrNone)
    {
        var results = new List<MergeResult>();
        if (master == null || duplicates == null)
        {
            return results;
        }

        foreach (var duplicate in duplicates)
        {
            if (duplicate == null) continue;

            var failure = ValidateMerge(master, duplicate);
            if (failure != null)
            {
                if (allOrNone)
                {
                    throw new DmlException(failure);
                }

                results.add(FailedMerge(failure, master.Id != null && duplicate.Id != null ? "INVALID_ID_FIELD" : "MERGE_FAILED"));
                continue;
            }

            DropSharedMemberships(master, duplicate);
            var updatedRelatedIds = ReparentMergeChildren(master, duplicate);
            if (duplicate.Id != null)
            {
                MergeTriggers.DeleteLoser(master, duplicate);
                MarkMerged(master, duplicate);
            }
            StandardRecordDefaults.Lenient(() => Database.update(master));

            var mergedRecordIds = new List<ID>();
            if (duplicate.Id != null)
            {
                mergedRecordIds.add(duplicate.Id);
            }

            results.add(new MergeResult
            {
                mergedId = master.Id,
                success = true,
                updatedRelatedIds = new List<string>(updatedRelatedIds.Select(x => x?.ToString())),
                mergedRecordIds = new List<string>(mergedRecordIds.Select(x => x.ToString()))
            });
        }

        return results;
    }

    private static string ValidateMerge(SObject master, SObject duplicate)
    {
        if (!string.Equals(master.ApiName, duplicate.ApiName, StringComparison.OrdinalIgnoreCase))
        {
            if (master.Id != null && duplicate.Id != null) return "Id " + duplicate.Id + " is not a valid type of id for merging with the master record id " + master.Id.to15();
            return "Merge failed. Master and duplicate records must be the same sObject type.";
        }

        if (master.Id != null && duplicate.Id != null && master.Id.Equals(duplicate.Id))
        {
            return "The master record id " + master.Id + " appears in the merge id list";
        }

        return null;
    }

    private static MergeResult FailedMerge(string message, string code = "MERGE_FAILED")
    {
        var result = new MergeResult { success = false };
        result.errors.add(new Error { message = message, statusCode = code });
        return result;
    }

    private static List<ID> ReparentMergeChildren(SObject master, SObject duplicate, bool quiet = false)
    {
        var updatedRelatedIds = new List<ID>();
        if (master?.Id == null || duplicate?.Id == null)
        {
            return updatedRelatedIds;
        }

        var seen = new Set<ID>();
        foreach (var objectName in SchemaCatalog.GlobalDescribe().keySet())
        {
            if (SkipMergeScan(objectName))
            {
                continue;
            }

            var fields = SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap();
            if (fields == null)
            {
                continue;
            }

            foreach (var fieldName in fields.keySet())
            {
                if (!IsMergeLookup(fields.get(fieldName), master.ApiName) || SchemaCatalog.SkipGeneratedMergeScan(objectName, fieldName, duplicate.Id))
                {
                    continue;
                }

                List<SObject> children;
                try
                {
                    children = QueryMergeChildren(objectName, fieldName, duplicate.Id);
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (var child in children)
                {
                    if (child?.Id == null || child.Id.Equals(master.Id) || child.Id.Equals(duplicate.Id))
                    {
                        continue;
                    }

                    if (KeepsMergeChild(objectName, child, seen, updatedRelatedIds)) continue;
                    var patch = SchemaCatalog.NewSObject(child.ApiName);
                    patch.Id = child.Id;
                    patch.put(fieldName, master.Id);
                    MoveChild(patch, quiet);
                    if (seen.add(child.Id))
                    {
                        updatedRelatedIds.add(child.Id);
                    }
                }
            }
        }

        return updatedRelatedIds;
    }

    private static bool SkipMergeScan(string objectName) =>
        string.Equals(objectName, "Organization", StringComparison.OrdinalIgnoreCase)
        || string.Equals(objectName, "StaticResource", StringComparison.OrdinalIgnoreCase)
        || string.Equals(objectName, "AggregateResult", StringComparison.OrdinalIgnoreCase)
        || string.Equals(objectName, "Name", StringComparison.OrdinalIgnoreCase);

    private static bool IsMergeLookup(SObjectField field, string masterType)
    {
        var describe = field?.getDescribe();
        if (describe == null || describe.getType() != DisplayType.REFERENCE)
        {
            return false;
        }

        var fieldName = describe.getName();
        if (string.Equals(fieldName, "Id", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fieldName, "OwnerId", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fieldName, "CreatedById", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fieldName, "LastModifiedById", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fieldName, "RecordTypeId", StringComparison.OrdinalIgnoreCase)
            || string.Equals(fieldName, "MasterRecordId", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        foreach (var reference in describe.getReferenceTo() ?? new List<SObjectType>())
        {
            if (reference != null && string.Equals(reference.ToString(), masterType, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static List<SObject> QueryMergeChildren(string objectName, string fieldName, ID duplicateId)
    {
        var binds = new Map<string, object>();
        binds.put("duplicateId", duplicateId);
        return Limits.Unmetered(() => Database.queryWithBinds(
            "SELECT Id FROM " + objectName + " WHERE " + fieldName + " = :duplicateId",
            binds,
            Apex.System.System.AccessLevel.SYSTEM_MODE));
    }

    public static Savepoint setSavepoint() => Track(EventBusRuntime.Savepoint());
    public static void rollback(Savepoint savepoint) { Unwind(savepoint, false); EventBusRuntime.Rollback(savepoint); AsyncRuntime.RollbackTo(savepoint); }

    public partial class QueryLocator
    {
        private readonly Func<List<SObject>> source;
        public string Query { get; }
        public QueryLocator(string query) { Query = query; }
        public QueryLocator(string query, Func<List<SObject>> source) { Query = query; this.source = source; }
        public string getQuery() => Query;
        public List<SObject> records() => Evaluate();
        public QueryLocatorIterator iterator() => Reader();
    }

    public partial class QueryLocatorIterator : Iterator<SObject>
    {
        public QueryLocatorIterator(IEnumerable<SObject> source) : base(source) { }
    }

    public partial class DMLOptions
    {
        public ApexBoolean AllowFieldTruncation { get; set; }
        public string LocaleOptions { get; set; }
        // Unset in Salesforce. Passed to Database.insert or update, unset means partial success.
        public ApexBoolean OptAllOrNone { get; set; }
        public AssignmentRuleHeader assignmentRuleHeader { get; set; }
        public DuplicateRuleHeader duplicateRuleHeader { get; set; }
        public EmailHeader emailHeader { get; set; }

        public DMLOptions()
        {
            assignmentRuleHeader = new AssignmentRuleHeader();
            duplicateRuleHeader = new DuplicateRuleHeader();
            emailHeader = new EmailHeader();
        }

        public ApexBoolean allowFieldTruncation { get => AllowFieldTruncation; set => AllowFieldTruncation = value; }
        public string localeOptions { get => LocaleOptions; set => LocaleOptions = value; }
        public DuplicateRuleHeader DuplicateRuleHeader { get => duplicateRuleHeader; set => duplicateRuleHeader = value; }
        public ApexBoolean optAllOrNone { get => OptAllOrNone; set => OptAllOrNone = value; }

        public bool getAllowFieldTruncation() => AllowFieldTruncation ?? false;
        public void setAllowFieldTruncation(bool value) => AllowFieldTruncation = value;
        public string getLocaleOptions() => LocaleOptions;
        public void setLocaleOptions(string value) => LocaleOptions = value;
        public bool getOptAllOrNone() => OptAllOrNone ?? true;
        public void setOptAllOrNone(bool value) => OptAllOrNone = value;
    }

    public partial class AssignmentRuleHeader
    {
        // Apex declares this header field as a String and does not validate it.
        public string assignmentRuleId { get; set; }
        public ApexBoolean useDefaultRule { get; set; }
    }

    public partial class DuplicateRuleHeader
    {
        public ApexBoolean allowSave { get; set; }
        public ApexBoolean runAsCurrentUser { get; set; }
        public ApexBoolean AllowSave { get => allowSave; set => allowSave = value; }
        public ApexBoolean RunAsCurrentUser { get => runAsCurrentUser; set => runAsCurrentUser = value; }
        public bool getAllowSave() => allowSave ?? false;
        public void setAllowSave(bool value) => allowSave = value;
        public bool getRunAsCurrentUser() => runAsCurrentUser ?? false;
        public void setRunAsCurrentUser(bool value) => runAsCurrentUser = value;
    }

    public partial class EmailHeader
    {
        public ApexBoolean triggerAutoResponseEmail { get; set; }
        public ApexBoolean triggerOtherEmail { get; set; }
        public ApexBoolean triggerUserEmail { get; set; }
    }

    // optAllOrNone counts only when the options are passed to Database.insert or update.
    private static bool AllOrNone(SObject record, bool fallback) => fallback;

    private static void ApplyOptions(SObject record, DMLOptions options)
    {
        if (record != null && options != null)
        {
            record.setOptions(options);
        }
    }

    private static void ApplyOptions(List<SObject> records, DMLOptions options)
    {
        if (records == null || options == null)
        {
            return;
        }

        foreach (var record in records)
        {
            ApplyOptions(record, options);
        }
    }

    public partial class LeadConvert
    {
        public ID leadId;
        public string convertedStatus;
        public bool doNotCreateOpportunity;
        public void setLeadId(ID value) => leadId = value;
        public ID getLeadId() => leadId;
        public void setConvertedStatus(string value) => convertedStatus = value;
        public string getConvertedStatus() => convertedStatus;
        public void setDoNotCreateOpportunity(bool value) => doNotCreateOpportunity = value;
        public bool isDoNotCreateOpportunity() => doNotCreateOpportunity;
        public void setAccountId(ID value) => accountId = value;
        public void setContactId(ID value) => contactId = value;
        public void setOwnerId(ID value) => ownerId = value;
    }

    public partial class LeadConvertResult
    {
        public bool success { get; set; } = true;
        public bool isSuccess() => success;
        public ID getLeadId() => leadId;
        public ID getAccountId() => accountId;
        public ID getContactId() => contactId;
        public ID getOpportunityId() => opportunityId;
        public ID leadId { get; set; }
        public ID accountId { get; set; }
        public ID contactId { get; set; }
        public ID opportunityId { get; set; }
    }

    public static LeadConvertResult convertLead(LeadConvert request) => convertLead(new List<LeadConvert> { request }, true).get(0);
    public static List<LeadConvertResult> convertLead(List<LeadConvert> requests, bool allOrNone) => Limits.AsConversion(requests?.Count ?? 0, () => ConvertEach(requests, allOrNone));

    private static List<LeadConvertResult> ConvertEach(List<LeadConvert> requests, bool allOrNone)
    {
        var results = new List<LeadConvertResult>();
        foreach (var request in requests ?? new List<LeadConvert>())
        {
            var lead = LocalDatabase.GetById(request?.getLeadId());
            if (StandardRecordDefaults.BadConversion(request?.getConvertedStatus()) is { } bad)
            {
                if (allOrNone) throw new DmlException("ConvertLead failed. First exception on row " + results.Count + "; first error: " + bad.statusCode + ", " + bad.message + ": []");
                results.add(new LeadConvertResult { leadId = request.getLeadId(), success = false, errors = new List<Error> { bad } });
                continue;
            }
            var created = false;
            var account = request?.ExistingAccount() ?? SchemaCatalog.NewSObject("Account");
            if (account.Id == null)
            {
                account.Name = lead?.get("Company") as string ?? lead?.Name ?? "Converted";
                StandardRecordDefaults.MapLead(lead, account);
                request?.ApplyOwner(account);
                insert(account);
            }
            var contact = request?.ExistingContact() ?? SchemaCatalog.NewSObject("Contact");
            if (contact.Id == null)
            {
                contact.put("LastName", lead?.get("LastName") ?? lead?.Name ?? "Converted");
                contact.put("AccountId", account.Id);
                StandardRecordDefaults.MapLead(lead, contact);
                request?.ApplyOwner(contact);
                insert(contact);
            }
            ID opportunityId = null;
            if (request == null || !request.isDoNotCreateOpportunity())
            {
                var opportunity = request?.ExistingOpportunity() ?? SchemaCatalog.NewSObject("Opportunity");
                if (opportunity.Id == null) {
                opportunity.Name = request?.getOpportunityName() ?? account.Name;
                StandardRecordDefaults.MapLead(lead, opportunity);
                request?.ApplyOwner(opportunity);
                opportunity.put("StageName", "Prospecting");
                opportunity.put("CloseDate", StandardRecordDefaults.ConversionClose());
                created = true;
                opportunity.put("AccountId", account.Id);
                insert(opportunity);
                }
                opportunityId = opportunity.Id;
            }

            MarkLeadConverted(lead, request, account.Id, contact.Id, opportunityId);
            StandardRecordDefaults.AfterConversion(lead, account.Id, contact.Id, opportunityId, created);

            results.add(new LeadConvertResult
            {
                leadId = request?.getLeadId(),
                accountId = account.Id,
                contactId = contact.Id,
                opportunityId = opportunityId,
                success = true
            });
        }

        return results;
    }

    private static void MarkLeadConverted(SObject lead, LeadConvert request, ID accountId, ID contactId, ID opportunityId)
    {
        if (lead?.Id == null)
        {
            return;
        }

        var fields = lead.getSObjectType()?.getDescribe()?.fields?.getMap();
        var patch = SchemaCatalog.NewSObject("Lead");
        patch.Id = lead.Id;
        var wrote = false;

        void SetIfPresent(string fieldName, object value)
        {
            if (fields?.get(fieldName) == null)
            {
                return;
            }

            patch.put(fieldName, value);
            wrote = true;
        }

        var convertedStatus = request?.getConvertedStatus();
        if (!string.IsNullOrWhiteSpace(convertedStatus))
        {
            SetIfPresent("Status", convertedStatus);
        }

        SetIfPresent("IsConverted", true);
        SetIfPresent("ConvertedAccountId", accountId);
        SetIfPresent("ConvertedContactId", contactId);
        if (opportunityId != null)
        {
            SetIfPresent("ConvertedOpportunityId", opportunityId);
        }

        SetIfPresent("ConvertedDate", Date.today());
        if (wrote)
        {
            update(patch);
        }
    }

    public static QueryLocator getQueryLocator(string query) => new QueryLocator(query).Counted();
    public static QueryLocator getQueryLocatorWithBinds(string query, Map<string, object> binds, Apex.System.System.AccessLevel accessLevel)
    {
        using var sharing = SharingRuntime.Enter(query, accessLevel);
        return getQueryLocatorWithBinds(query, SecurityEnforcement.Prepare(query, accessLevel), binds);
    }
    private static QueryLocator getQueryLocatorWithBinds(string query, string stripped, Map<string, object> binds) =>
        new QueryLocator(query, () => queryWithBinds(stripped, binds, Apex.System.System.AccessLevel.SYSTEM_MODE)).Counted();
    public static QueryLocator getQueryLocator(IEnumerable<SObject> rows)
    {
        var captured = new List<SObject>(rows);
        return new QueryLocator(null, () => captured);
    }
    public static QueryLocator getQueryLocator(IEnumerable<SObject> rows, Apex.System.System.AccessLevel accessLevel) => getQueryLocator(rows);

    public static ID executeBatch(object batch) => executeBatch(batch, 200);
    public static ID executeBatch(object batch, int? scope) => executeBatch(batch, Wide21DCompat.BatchSize(scope));
    public static ID executeBatch(object batch, int scope)
    {
        batch = Wide6BCompat.Unwrap(batch) ?? throw new NullPointerException("Argument 'batchable' cannot be null");
        Wide12CCompat.CheckBatch(scope);
        var jobId = AsyncRuntime.BeginJob(AsyncJobKind.Batch, AsyncRuntime.JobClassName(batch), null);
        Limits.RecordAsyncCall();
        AsyncRuntime.HoldOverflow(jobId);
        if (Wide12CCompat.HoldsBatch) return jobId;
        batch = JobCopy.Of(batch);
        AsyncRuntime.Enqueue(jobId, () => RunBatch(batch, scope, jobId));
        return jobId;
    }

    public interface Batchable<T>
    {
        object start(BatchableContext context);
        void execute(BatchableContext context, List<T> scope);
        void finish(BatchableContext context);
    }

    public interface BatchableContext
    {
        ID getJobId();
        ID getChildJobId();
    }

    public interface Stateful { }

    private static void RunBatch(object batch, int scope, ID jobId)
    {
        AsyncRuntime.Run(AsyncJobKind.Batch, () => CorpusApiRuntime.RunBatch(batch, jobId, () =>
        {
            var context = new JobContext(jobId);
            Wide6BCompat.TrackBatch("START");
            if (AsyncRuntime.Find(jobId) is { } tracked) tracked.Status = "Preparing";
            var submitted = batch is Stateful ? null : JobCopy.Of(batch);
            var starter = AsyncCompat.BatchMethod(batch, "start");
            var start = starter?.Invoke(batch, new object[] { context });
            Wide21DCompat.CheckStart(start, starter != null);
            var rows = AsyncCompat.BatchRows(start);
            if (submitted != null) JobCopy.Restore(batch, submitted);
            else JobCopy.DropTransient(batch);
            var execute = AsyncCompat.BatchMethod(batch, "execute");
            Wide12CCompat.BatchStarted(jobId, start, rows.Count, scope);
            AsyncCompat.RunChunks(batch, context, execute, rows, scope);

            Wide12CCompat.BatchFinishing(jobId);
            Wide6BCompat.TrackBatch("FINISH");
            AsyncCompat.BatchMethod(batch, "finish")?.Invoke(batch, new object[] { context });
        }));
    }

    private static List<SaveResult> InsertActivities(List<SObject> records, bool allOrNone)
    {
        var results = DataCompatRuntime.AfterSave(records, LocalDatabase.InsertHandler(records, allOrNone), false);
        ActivityAccountRuntime.Apply(records, results);
        return results;
    }

    private static List<SaveResult> UpdateActivities(List<SObject> records, bool allOrNone)
    {
        var results = DataCompatRuntime.AfterSave(records, LocalDatabase.UpdateHandler(records, allOrNone), true);
        ActivityAccountRuntime.Apply(records, results);
        return results;
    }

    private static List<UpsertResult> UpsertActivities(List<SObject> records, bool allOrNone)
    {
        var existed = new bool[records?.size() ?? 0];
        for (var i = 0; i < existed.Length; i++)
        {
            existed[i] = records.get(i)?.Id != null;
        }

        var results = DataCompatRuntime.AfterSave(records, LocalDatabase.UpsertHandler(records, allOrNone), existed.Any(e => e));
        if (results != null && results.size() == existed.Length)
        {
            for (var i = 0; i < existed.Length; i++)
            {
                var result = results.get(i);
                if (result != null)
                {
                    result.created = !existed[i] && result.isSuccess();
                }
            }
        }

        ActivityAccountRuntime.Apply(records);
        return results;
    }

    private static List<SaveResult> SaveHolidays(
        List<SObject> records,
        bool allOrNone,
        bool updating,
        Func<List<SObject>, bool, List<SaveResult>> save)
    {
        if (records == null || records.size() == 0)
        {
            return save(records, allOrNone);
        }

        var errors = new string[records.size()];
        var failed = false;
        for (var i = 0; i < records.size(); i++)
        {
            errors[i] = BusinessHoursRuntime.ValidateHoliday(records[i], updating);
            if (errors[i] == null)
            {
                continue;
            }

            failed = true;
            if (allOrNone)
            {
                throw new DmlException(errors[i]);
            }
        }

        if (!failed)
        {
            return save(records, allOrNone);
        }

        var ready = new List<SObject>();
        for (var i = 0; i < records.size(); i++)
        {
            if (errors[i] == null)
            {
                ready.add(records[i]);
            }
        }

        var saved = ready.size() == 0 ? new List<SaveResult>() : save(ready, false);
        var results = new List<SaveResult>();
        var cursor = 0;
        for (var i = 0; i < records.size(); i++)
        {
            if (errors[i] != null)
            {
                var result = new SaveResult { success = false };
                result.errors.add(new Error { message = errors[i], statusCode = "REQUIRED_FIELD_MISSING" });
                results.add(result);
                continue;
            }

            results.add(saved[cursor]);
            cursor++;
        }

        return results;
    }
}
