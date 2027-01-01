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
            var aggregate = new AggregateResult();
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

public class Database
{
    public static QueryRows query(string query) => queryWithBinds(query, new Map<string, object>(), Apex.System.System.AccessLevel.SYSTEM_MODE);
    public static QueryRows query(string query, Apex.System.System.AccessLevel accessLevel) => queryWithBinds(query, new Map<string, object>(), accessLevel);
    public static QueryRows queryWithBinds(string query, Map<string, object> binds, Apex.System.System.AccessLevel accessLevel)
    {
        if (LocalDatabase.QueryHandler == null) throw new QueryException("Moxygen in-memory database is not initialized");
        var rows = LocalDatabase.QueryHandler(query, binds ?? new Map<string, object>()) ?? new List<SObject>();
        Limits.recordQuery(rows.size());
        ActivityAccountRuntime.ApplyQuery(rows);
        FormulaRuntime.Apply(rows);
        BusinessHoursRuntime.ApplyNextOccurrence(rows);
        return new QueryRows(rows);
    }

    public static List<AggregateResult> aggregateQuery(string query) => aggregateQueryWithBinds(query, new Map<string, object>());

    public static List<AggregateResult> aggregateQueryWithBinds(string query, Map<string, object> binds)
    {
        if (LocalDatabase.AggregateHandler == null) throw new QueryException("Moxygen in-memory database is not initialized");
        var rows = LocalDatabase.AggregateHandler(query, binds ?? new Map<string, object>()) ?? new List<AggregateResult>();
        Limits.recordQuery(rows.size());
        return rows;
    }

    public static int countQuery(string query)
    {
        var count = LocalDatabase.CountHandler?.Invoke(query, new Map<string, object>()) ?? Database.query(query).size();
        if (LocalDatabase.CountHandler != null)
        {
            Limits.recordQuery(count);
        }

        return count;
    }
    public static int countQuery(string query, Apex.System.System.AccessLevel accessLevel) => countQuery(query);
    public static int countQueryWithBinds(string query, Map<string, object> binds, Apex.System.System.AccessLevel accessLevel)
    {
        var count = LocalDatabase.CountHandler?.Invoke(query, binds ?? new Map<string, object>()) ?? Database.queryWithBinds(query, binds, accessLevel).size();
        if (LocalDatabase.CountHandler != null)
        {
            Limits.recordQuery(count);
        }

        return count;
    }

    public static SaveResult insert(SObject record) => insert(record, AllOrNone(record, true));
    public static SaveResult insert(SObject record, bool allOrNone) => insert(new List<SObject> { record }, allOrNone).get(0);
    public static SaveResult insert(SObject record, DMLOptions options)
    {
        ApplyOptions(record, options);
        return insert(record, options?.OptAllOrNone ?? AllOrNone(record, true));
    }
    public static List<SaveResult> insert(List<SObject> records) => insert(records, true);
    public static List<SaveResult> insert(List<SObject> records, bool allOrNone)
    {
        Limits.recordDml(records?.size() ?? 0);
        return SaveHolidays(records, allOrNone, updating: false, (ready, flag) =>
        {
            ActivityAccountRuntime.Prepare(ready);
            return TriggerDispatcher.Insert(ready, flag, InsertActivities);
        });
    }
    public static List<SaveResult> insert(List<SObject> records, DMLOptions options)
    {
        ApplyOptions(records, options);
        return insert(records, options?.OptAllOrNone ?? true);
    }
    public static List<SaveResult> insert(List<SObject> records, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => insert(records, allOrNone);
    public static SaveResult insert(SObject record, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => insert(record, allOrNone);

    public static SaveResult update(SObject record) => update(record, AllOrNone(record, true));
    public static SaveResult update(SObject record, bool allOrNone) => update(new List<SObject> { record }, allOrNone).get(0);
    public static SaveResult update(SObject record, DMLOptions options)
    {
        ApplyOptions(record, options);
        return update(record, options?.OptAllOrNone ?? AllOrNone(record, true));
    }
    public static List<SaveResult> update(List<SObject> records) => update(records, true);
    public static List<SaveResult> update(List<SObject> records, bool allOrNone)
    {
        Limits.recordDml(records?.size() ?? 0);
        return UpdateWithoutLimits(records, allOrNone);
    }
    internal static List<SaveResult> UpdateWithoutLimits(List<SObject> records, bool allOrNone)
    {
        return SaveHolidays(records, allOrNone, updating: true, (ready, flag) =>
        {
            ActivityAccountRuntime.Prepare(ready);
            return TriggerDispatcher.Update(ready, flag, UpdateActivities);
        });
    }
    public static List<SaveResult> update(List<SObject> records, DMLOptions options)
    {
        ApplyOptions(records, options);
        return update(records, options?.OptAllOrNone ?? true);
    }
    public static List<SaveResult> update(List<SObject> records, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => update(records, allOrNone);
    public static SaveResult update(SObject record, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => update(record, allOrNone);

    public static UpsertResult upsert(SObject record) => upsert(new List<SObject> { record }, true).get(0);
    public static UpsertResult upsert(SObject record, string externalIdField) => upsert(new List<SObject> { record }, externalIdField, true).get(0);
    public static List<UpsertResult> upsert(List<SObject> records, string externalIdField, bool allOrNone)
    {
        if (records != null && !string.IsNullOrWhiteSpace(externalIdField))
        {
            var field = externalIdField.Substring(externalIdField.LastIndexOf('.') + 1);
            if (!string.Equals(field, "Id", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var record in records)
                {
                    ResolveExternalId(record, field);
                }
            }
        }

        return upsert(records, allOrNone);
    }

    // Matching an external id is part of the DML call and uses no SOQL limit.
    private static void ResolveExternalId(SObject record, string field)
    {
        if (record == null || record.Id != null || record.get(field) == null || LocalDatabase.QueryHandler == null)
        {
            return;
        }

        var value = Convert.ToString(record.get(field), global::System.Globalization.CultureInfo.InvariantCulture)?.Replace("'", "\\'");
        var existing = LocalDatabase.QueryHandler("SELECT Id FROM " + record.ApiName + " WHERE " + field + " = '" + value + "' LIMIT 1", new Map<string, object>());
        if (existing != null && existing.size() > 0)
        {
            record.Id = existing.get(0).Id;
        }
    }
    public static List<UpsertResult> upsert(List<SObject> records) => upsert(records, true);
    public static List<UpsertResult> upsert(List<SObject> records, bool allOrNone)
    {
        Limits.recordDml(records?.size() ?? 0);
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

        ActivityAccountRuntime.Prepare(records);
        return TriggerDispatcher.Upsert(records, allOrNone, UpsertActivities);
    }
    public static UpsertResult upsert(SObject record, bool allOrNone) => upsert(new List<SObject> { record }, allOrNone).get(0);
    public static UpsertResult upsert(SObject record, SObjectField field) => upsert(record, field, true);
    public static UpsertResult upsert(SObject record, SObjectField field, bool allOrNone) => upsert(new List<SObject> { record }, field, allOrNone).get(0);
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field) => upsert(records, field, true);
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field, bool allOrNone) =>
        upsert(records ?? new List<SObject>(), field?.getDescribe()?.getName(), allOrNone);
    public static UpsertResult upsert(SObject record, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => upsert(record, allOrNone);
    public static UpsertResult upsert(SObject record, SObjectField field, Apex.System.System.AccessLevel accessLevel) => upsert(record, field, true);
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field, Apex.System.System.AccessLevel accessLevel) => upsert(records, field, true);
    public static UpsertResult upsert(SObject record, SObjectField field, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => upsert(record, field, allOrNone);
    public static List<UpsertResult> upsert(List<SObject> records, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => upsert(records, allOrNone);
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => upsert(records, field, allOrNone);

    public static UndeleteResult undelete(SObject record) => undelete(record, true);
    public static UndeleteResult undelete(ID id) => undelete(id, true);
    public static List<UndeleteResult> undelete(List<ID> ids) => undelete(ids, true);
    public static List<DeleteResult> delete(List<ID> ids) => delete(ids, true);

    public static DeleteResult delete(SObject record) => delete(record, true);
    public static DeleteResult delete(SObject record, bool allOrNone) => delete(new List<SObject> { record }, allOrNone).get(0);
    public static DeleteResult delete(ID id) => delete(id, true);
    public static DeleteResult delete(ID id, bool allOrNone)
    {
        var record = LocalDatabase.GetById(id);
        return delete(record, allOrNone);
    }
    public static List<DeleteResult> delete(List<SObject> records) => delete(records, true);
    public static List<DeleteResult> delete(List<SObject> records, bool allOrNone)
    {
        Limits.recordDml(records?.size() ?? 0);
        return TriggerDispatcher.Delete(records, allOrNone, DataCompatRuntime.Delete);
    }

    public static UndeleteResult undelete(SObject record, bool allOrNone) => undelete(new List<SObject> { record }, allOrNone).get(0);
    public static List<UndeleteResult> undelete(List<SObject> records) => undelete(records, true);
    public static UndeleteResult undelete(SObject record, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => undelete(record, allOrNone);
    public static List<UndeleteResult> undelete(List<SObject> records, bool allOrNone)
    {
        Limits.recordDml(records?.size() ?? 0);
        return TriggerDispatcher.Undelete(records, allOrNone, DataCompatRuntime.Undelete);
    }
    public static List<UndeleteResult> undelete(List<SObject> records, bool allOrNone, Apex.System.System.AccessLevel accessLevel) => undelete(records, allOrNone);
    public static UndeleteResult undelete(ID id, bool allOrNone) => undelete(LocalDatabase.GetById(id), allOrNone);
    public static List<UndeleteResult> undelete(List<ID> ids, bool allOrNone)
    {
        var records = new List<SObject>();
        foreach (var id in ids) records.add(LocalDatabase.GetById(id));
        return undelete(records, allOrNone);
    }
    public static List<DeleteResult> delete(List<ID> ids, bool allOrNone)
    {
        var records = new List<SObject>();
        foreach (var id in ids) records.add(LocalDatabase.GetById(id));
        return delete(records, allOrNone);
    }

    public class Error
    {
        public string message { get; set; }
        public string statusCode { get; set; }
        public string getMessage() => message;
        private List<string> errorFields;
        internal void AddField(string field) => (errorFields ??= new List<string>()).add(field);
        public List<string> getFields() => errorFields == null ? new() : new List<string>(errorFields);
        public string getStatusCode() => statusCode;
    }

    public class SaveResult
    {
        public bool success { get; set; }
        public string id { get; set; }
        public List<Error> errors { get; set; } = new();
        public bool isSuccess() => success;
        public ID getId() => string.IsNullOrEmpty(id) ? null : ID.valueOf(id);
        public List<Error> getErrors() => errors ?? new List<Error>();
    }

    public class UpsertResult : SaveResult
    {
        public bool created { get; set; }
        public bool isCreated() => created;
    }

    public class DeleteResult : SaveResult { }
    public class UndeleteResult : SaveResult { }

    public class MergeResult
    {
        public bool success { get; set; } = true;
        public bool isSuccess() => success;
        public ID getId() => mergedId;
        public ID mergedId { get; set; }
        public List<ID> updatedRelatedIds { get; set; } = new();
        public List<ID> mergedRecordIds { get; set; } = new();
        public List<Error> errors { get; set; } = new();
        public List<ID> getUpdatedRelatedIds() => updatedRelatedIds ?? new();
        public List<ID> getMergedRecordIds() => mergedRecordIds ?? new();
        public List<Error> getErrors() => errors ?? new List<Error>();
    }

    public static MergeResult merge(SObject master, SObject duplicate) => merge(master, new List<SObject> { duplicate }, true).get(0);
    public static MergeResult merge(SObject master, ID duplicateId) => merge(master, LocalDatabase.GetById(duplicateId));
    public static MergeResult merge(SObject master, SObject duplicate, bool allOrNone) => merge(master, new List<SObject> { duplicate }, allOrNone).get(0);
    public static MergeResult merge(SObject master, ID duplicateId, bool allOrNone) => merge(master, LocalDatabase.GetById(duplicateId), allOrNone);
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates) => merge(master, duplicates, true);
    public static List<MergeResult> merge(SObject master, List<ID> duplicateIds) => merge(master, duplicateIds, true);
    public static List<MergeResult> merge(SObject master, List<ID> duplicateIds, bool allOrNone) => merge(master, new List<SObject>(duplicateIds.Select(LocalDatabase.GetById)), allOrNone);
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates, bool allOrNone)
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

                results.add(FailedMerge(failure));
                continue;
            }

            var masterFields = master.getSObjectType()?.getDescribe()?.fields?.getMap();
            foreach (var field in duplicate.getPopulatedFieldsAsMap())
            {
                if (masterFields != null && masterFields.get(field.Key) == null)
                {
                    continue;
                }

                if (master.get(field.Key) == null)
                {
                    master.put(field.Key, field.Value);
                }
            }

            var updatedRelatedIds = ReparentMergeChildren(master, duplicate);
            Database.update(master);
            if (duplicate.Id != null)
            {
                Database.delete(duplicate);
            }

            var mergedRecordIds = new List<ID>();
            if (duplicate.Id != null)
            {
                mergedRecordIds.add(duplicate.Id);
            }

            results.add(new MergeResult
            {
                mergedId = master.Id,
                success = true,
                updatedRelatedIds = updatedRelatedIds,
                mergedRecordIds = mergedRecordIds
            });
        }

        return results;
    }

    private static string ValidateMerge(SObject master, SObject duplicate)
    {
        if (!string.Equals(master.ApiName, duplicate.ApiName, StringComparison.OrdinalIgnoreCase))
        {
            return "Merge failed. Master and duplicate records must be the same sObject type.";
        }

        if (master.Id != null && duplicate.Id != null && master.Id.Equals(duplicate.Id))
        {
            return "Merge failed. Cannot merge a record with itself.";
        }

        return null;
    }

    private static MergeResult FailedMerge(string message)
    {
        var result = new MergeResult { success = false };
        result.errors.add(new Error { message = message, statusCode = "MERGE_FAILED" });
        return result;
    }

    private static List<ID> ReparentMergeChildren(SObject master, SObject duplicate)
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
                if (!IsMergeLookup(fields.get(fieldName), master.ApiName))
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

                    var patch = SchemaCatalog.NewSObject(child.ApiName);
                    patch.Id = child.Id;
                    patch.put(fieldName, master.Id);
                    Database.update(patch);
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
            || string.Equals(fieldName, "RecordTypeId", StringComparison.OrdinalIgnoreCase))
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
        return Database.queryWithBinds(
            "SELECT Id FROM " + objectName + " WHERE " + fieldName + " = :duplicateId",
            binds,
            Apex.System.System.AccessLevel.SYSTEM_MODE);
    }

    public static Savepoint setSavepoint() => LocalDatabase.SetSavepointHandler?.Invoke() ?? new Savepoint();
    public static void rollback(Savepoint savepoint)
    {
        if (savepoint != null)
        {
            LocalDatabase.RollbackHandler?.Invoke(savepoint);
        }
    }

    public class QueryLocator
    {
        private readonly Func<List<SObject>> source;
        public string Query { get; }
        public QueryLocator(string query) { Query = query; }
        public QueryLocator(string query, Func<List<SObject>> source) { Query = query; this.source = source; }
        public string getQuery() => Query;
        public List<SObject> records() => source == null ? Database.query(Query) : source();
        public QueryLocatorIterator iterator() => new(records());
    }

    public class QueryLocatorIterator : Iterator<SObject>
    {
        public QueryLocatorIterator(IEnumerable<SObject> source) : base(source) { }
    }

    public class DMLOptions
    {
        public bool AllowFieldTruncation { get; set; }
        public string LocaleOptions { get; set; }
        public bool OptAllOrNone { get; set; } = true;
        public AssignmentRuleHeader assignmentRuleHeader { get; set; }
        public DuplicateRuleHeader duplicateRuleHeader { get; set; }
        public EmailHeader emailHeader { get; set; }

        public DMLOptions()
        {
            assignmentRuleHeader = new AssignmentRuleHeader();
            duplicateRuleHeader = new DuplicateRuleHeader();
            emailHeader = new EmailHeader();
        }

        public bool allowFieldTruncation { get => AllowFieldTruncation; set => AllowFieldTruncation = value; }
        public string localeOptions { get => LocaleOptions; set => LocaleOptions = value; }
        public bool optAllOrNone { get => OptAllOrNone; set => OptAllOrNone = value; }

        public bool getAllowFieldTruncation() => AllowFieldTruncation;
        public void setAllowFieldTruncation(bool value) => AllowFieldTruncation = value;
        public string getLocaleOptions() => LocaleOptions;
        public void setLocaleOptions(string value) => LocaleOptions = value;
        public bool getOptAllOrNone() => OptAllOrNone;
        public void setOptAllOrNone(bool value) => OptAllOrNone = value;
    }

    public class AssignmentRuleHeader
    {
        public ID assignmentRuleId { get; set; }
        public bool useDefaultRule { get; set; }
    }

    public class DuplicateRuleHeader
    {
        public bool allowSave { get; set; }
        public bool runAsCurrentUser { get; set; }
    }

    public class EmailHeader
    {
        public bool triggerAutoResponseEmail { get; set; }
        public bool triggerOtherEmail { get; set; }
        public bool triggerUserEmail { get; set; }
    }

    private static bool AllOrNone(SObject record, bool fallback) => record?.getOptions()?.OptAllOrNone ?? fallback;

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

    public static List<DeleteResult> emptyRecycleBin(List<ID> ids)
    {
        var results = new List<DeleteResult>();
        foreach (var id in ids ?? new List<ID>())
        {
            results.add(new DeleteResult { id = id, success = true });
        }

        return results;
    }
    public static DeleteResult emptyRecycleBin(SObject record) => emptyRecycleBin(new List<ID> { record?.Id }).get(0);
    public static List<DeleteResult> emptyRecycleBin(List<SObject> records)
    {
        var ids = new List<ID>();
        foreach (var record in records ?? new List<SObject>()) ids.add(record?.Id);
        return emptyRecycleBin(ids);
    }

    public class LeadConvert
    {
        private ID leadId;
        private string convertedStatus;
        private bool doNotCreateOpportunity;
        public void setLeadId(ID value) => leadId = value;
        public ID getLeadId() => leadId;
        public void setConvertedStatus(string value) => convertedStatus = value;
        public string getConvertedStatus() => convertedStatus;
        public void setDoNotCreateOpportunity(bool value) => doNotCreateOpportunity = value;
        public bool isDoNotCreateOpportunity() => doNotCreateOpportunity;
        public void setAccountId(ID value) { }
        public void setContactId(ID value) { }
        public void setOwnerId(ID value) { }
    }

    public class LeadConvertResult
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
    public static List<LeadConvertResult> convertLead(List<LeadConvert> requests, bool allOrNone)
    {
        var results = new List<LeadConvertResult>();
        foreach (var request in requests ?? new List<LeadConvert>())
        {
            var lead = LocalDatabase.GetById(request?.getLeadId());
            var account = SchemaCatalog.NewSObject("Account");
            account.Name = lead?.get("Company") as string ?? lead?.Name ?? "Converted";
            insert(account);
            var contact = SchemaCatalog.NewSObject("Contact");
            contact.put("LastName", lead?.get("LastName") ?? lead?.Name ?? "Converted");
            contact.put("AccountId", account.Id);
            insert(contact);
            ID opportunityId = null;
            if (request == null || !request.isDoNotCreateOpportunity())
            {
                var opportunity = SchemaCatalog.NewSObject("Opportunity");
                opportunity.Name = account.Name;
                opportunity.put("StageName", "Prospecting");
                opportunity.put("CloseDate", Date.today().addDays(30));
                opportunity.put("AccountId", account.Id);
                insert(opportunity);
                opportunityId = opportunity.Id;
            }

            MarkLeadConverted(lead, request, account.Id, contact.Id, opportunityId);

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

    public static QueryLocator getQueryLocator(string query) => new(query);
    public static QueryLocator getQueryLocator(string query, Apex.System.System.AccessLevel accessLevel) => new(query);
    public static QueryLocator getQueryLocatorWithBinds(string query, Map<string, object> binds, Apex.System.System.AccessLevel accessLevel) =>
        new(query, () => queryWithBinds(query, binds, accessLevel));
    public static QueryLocator getQueryLocator(IEnumerable<SObject> rows)
    {
        var captured = new List<SObject>(rows);
        return new QueryLocator(null, () => captured);
    }
    public static QueryLocator getQueryLocator(IEnumerable<SObject> rows, Apex.System.System.AccessLevel accessLevel) => getQueryLocator(rows);

    public static ID executeBatch(object batch) => executeBatch(batch, 200);
    public static ID executeBatch(object batch, int scope)
    {
        var jobId = AsyncRuntime.BeginJob(AsyncJobKind.Batch, batch?.GetType().Name, null);
        Limits.recordQueueable();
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
        AsyncRuntime.Run(AsyncJobKind.Batch, () =>
        {
            var context = new JobContext(jobId);
            var start = batch.GetType().GetMethod("start")?.Invoke(batch, new object[] { context });
            var rows = new List<SObject>();
            if (start is QueryLocator locator)
            {
                rows = locator.records();
            }
            else if (start is global::System.Collections.IEnumerable raw)
            {
                foreach (var row in raw)
                {
                    if (row is SObject record)
                    {
                        rows.add(record);
                    }
                }
            }

            var execute = batch.GetType().GetMethod("execute");
            var scopeType = execute?.GetParameters().ElementAtOrDefault(1)?.ParameterType ?? typeof(List<SObject>);
            var size = scope <= 0 ? 200 : scope;
            for (var index = 0; index < rows.size(); index += size)
            {
                var chunk = (global::System.Collections.IList)Activator.CreateInstance(scopeType);
                for (var offset = index; offset < rows.size() && offset < index + size; offset++)
                {
                    chunk.Add(rows.get(offset));
                }

                execute?.Invoke(batch, new object[] { context, chunk });
            }

            batch.GetType().GetMethod("finish")?.Invoke(batch, new object[] { context });
        });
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
