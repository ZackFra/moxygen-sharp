using AccessLevel = Apex.System.System.AccessLevel;

namespace Apex.System;

public static partial class DataCompatRuntime
{
    internal static List<ID> TakeCascaded(ID root) =>
        root != null && cascaded.Remove(root, out var removed) ? removed : new List<ID>();
}

public partial class Database
{
    public interface AllowsCallouts { }
    public interface RaisesPlatformEvents { }

    public class EmptyRecycleBinResult : SaveResult { }

    public static EmptyRecycleBinResult emptyRecycleBin(SObject record) => emptyRecycleBin(new List<ID> { record?.Id }).get(0);
    public static EmptyRecycleBinResult emptyRecycleBin(ID id) => emptyRecycleBin(new List<ID> { id }).get(0);
    public static List<EmptyRecycleBinResult> emptyRecycleBin(List<SObject> records) =>
        emptyRecycleBin(new List<ID>((records ?? new List<SObject>()).Select(r => r?.Id)));

    public static List<EmptyRecycleBinResult> emptyRecycleBin(List<ID> ids)
    {
        ids ??= new List<ID>();
        if (ids.Count > 10000) throw new LimitException("Too many records for emptyRecycleBin: " + ids.Count);
        Limits.recordDml(ids.Count);
        var results = new List<EmptyRecycleBinResult>();
        foreach (var id in ids)
        {
            var result = new EmptyRecycleBinResult { id = id };
            if (id != null && CorpusApiRuntime.IsDeleted(id))
            {
                foreach (var child in DataCompatRuntime.TakeCascaded(id)) CorpusApiRuntime.Purge(child);
                CorpusApiRuntime.Purge(id);
                result.success = true;
            }
            else
            {
                result.errors.add(new Error { statusCode = StatusCode.INVALID_CROSS_REFERENCE_KEY, message = "invalid cross reference id" });
            }

            results.add(result);
        }

        return results;
    }

    // ---------- Access level overloads ----------

    public static SaveResult insert(SObject record, AccessLevel level) => insert(record);
    public static List<SaveResult> insert(List<SObject> records, AccessLevel level) => insert(records);
    public static SaveResult insert(SObject record, DMLOptions options, AccessLevel level) => insert(record, options);
    public static List<SaveResult> insert(List<SObject> records, DMLOptions options, AccessLevel level) => insert(records, options);
    public static SaveResult update(SObject record, AccessLevel level) => update(record);
    public static List<SaveResult> update(List<SObject> records, AccessLevel level) => update(records);
    public static SaveResult update(SObject record, DMLOptions options, AccessLevel level) => update(record, options);
    public static List<SaveResult> update(List<SObject> records, DMLOptions options, AccessLevel level) => update(records, options);
    public static UpsertResult upsert(SObject record, AccessLevel level) => upsert(record);
    public static List<UpsertResult> upsert(List<SObject> records, AccessLevel level) => upsert(records);

    public static DeleteResult delete(SObject record, AccessLevel level) => delete(record);
    public static List<DeleteResult> delete(List<SObject> records, AccessLevel level) => delete(records);
    public static DeleteResult delete(SObject record, bool allOrNone, AccessLevel level) => delete(record, allOrNone);
    public static List<DeleteResult> delete(List<SObject> records, bool allOrNone, AccessLevel level) => delete(records, allOrNone);
    public static DeleteResult delete(ID id, AccessLevel level) => delete(id);
    public static DeleteResult delete(ID id, bool allOrNone, AccessLevel level) => delete(id, allOrNone);
    public static List<DeleteResult> delete(List<ID> ids) => delete(ids, true);
    public static List<DeleteResult> delete(List<ID> ids, AccessLevel level) => delete(ids, true);
    public static List<DeleteResult> delete(List<ID> ids, bool allOrNone, AccessLevel level) => delete(ids, allOrNone);

    public static UndeleteResult undelete(SObject record) => undelete(record, true);
    public static UndeleteResult undelete(SObject record, AccessLevel level) => undelete(record, true);
    public static List<UndeleteResult> undelete(List<SObject> records, AccessLevel level) => undelete(records, true);
    public static UndeleteResult undelete(ID id) => undelete(id, true);
    public static UndeleteResult undelete(ID id, AccessLevel level) => undelete(id, true);
    public static UndeleteResult undelete(ID id, bool allOrNone, AccessLevel level) => undelete(id, allOrNone);
    public static List<UndeleteResult> undelete(List<ID> ids) => undelete(ids, true);
    public static List<UndeleteResult> undelete(List<ID> ids, AccessLevel level) => undelete(ids, true);
    public static List<UndeleteResult> undelete(List<ID> ids, bool allOrNone, AccessLevel level) => undelete(ids, allOrNone);

    public static MergeResult merge(SObject master, SObject duplicate, AccessLevel level) => merge(master, duplicate);
    public static MergeResult merge(SObject master, ID duplicate, AccessLevel level) => merge(master, duplicate);
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates, AccessLevel level) => merge(master, duplicates);
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates, bool allOrNone, AccessLevel level) => merge(master, duplicates, allOrNone);
    public static List<MergeResult> merge(SObject master, List<ID> duplicates, bool allOrNone, AccessLevel level) => merge(master, duplicates, allOrNone);

    public static void releaseSavepoint(Savepoint savepoint)
    {
        if (savepoint == null) throw new NullPointerException("Argument cannot be null.");
        savepoint.State = null;
    }

    public static SaveResult insertImmediate(SObject record) => insert(record);
    public static List<SaveResult> insertImmediate(List<SObject> records) => insert(records);
    public static SaveResult insertImmediate(SObject record, AccessLevel level) => insert(record);
    public static List<SaveResult> insertImmediate(List<SObject> records, AccessLevel level) => insert(records);
    public static SaveResult updateImmediate(SObject record) => update(record);
    public static List<SaveResult> updateImmediate(List<SObject> records) => update(records);
    public static SaveResult updateImmediate(SObject record, AccessLevel level) => update(record);
    public static List<SaveResult> updateImmediate(List<SObject> records, AccessLevel level) => update(records);
    public static DeleteResult deleteImmediate(SObject record) => delete(record);
    public static List<DeleteResult> deleteImmediate(List<SObject> records) => delete(records);
    public static DeleteResult deleteImmediate(SObject record, AccessLevel level) => delete(record);
    public static List<DeleteResult> deleteImmediate(List<SObject> records, AccessLevel level) => delete(records);

    // ---------- Lead conversion ----------

    public static LeadConvertResult convertLead(LeadConvert request, bool allOrNone) => convertLead(new List<LeadConvert> { request }, allOrNone).get(0);
    public static List<LeadConvertResult> convertLead(List<LeadConvert> requests) => convertLead(requests, true);
    public static LeadConvertResult convertLead(LeadConvert request, AccessLevel level) => convertLead(request);
    public static List<LeadConvertResult> convertLead(List<LeadConvert> requests, bool allOrNone, AccessLevel level) => convertLead(requests, allOrNone);

    public partial class LeadConvert
    {
        private ID accountId, contactId, ownerId, opportunityId, relatedPersonAccountId;
        private string opportunityName;
        private bool overwriteLeadSource, sendNotificationEmail, bypassAccountDedupe, bypassContactDedupe;

        public ID getAccountId() => accountId;
        public ID getContactId() => contactId;
        public ID getOwnerId() => ownerId;
        public ID getOpportunityId() => opportunityId;
        public void setOpportunityId(ID value) => opportunityId = value;
        public string getOpportunityName() => opportunityName;
        public void setOpportunityName(string value) => opportunityName = value;
        public ID getRelatedPersonAccountId() => relatedPersonAccountId;
        public void setRelatedPersonAccountId(ID value) => relatedPersonAccountId = value;
        public bool isOverwriteLeadSource() => overwriteLeadSource;
        public void setOverwriteLeadSource(bool value) => overwriteLeadSource = value;
        public bool isSendNotificationEmail() => sendNotificationEmail;
        public void setSendNotificationEmail(bool value) => sendNotificationEmail = value;
        public bool isBypassAccountDedupeCheck() => bypassAccountDedupe;
        public void setBypassAccountDedupeCheck(bool value) => bypassAccountDedupe = value;
        public bool isBypassContactDedupeCheck() => bypassContactDedupe;
        public void setBypassContactDedupeCheck(bool value) => bypassContactDedupe = value;

        internal SObject ExistingAccount() => Existing(accountId, "Account");
        internal SObject ExistingOpportunity() => Existing(opportunityId, "Opportunity");
        internal void ApplyOwner(SObject record) { if (ownerId != null) record.OwnerId = ownerId; }

        internal SObject ExistingContact()
        {
            var contact = Existing(contactId, "Contact");
            if (contact != null && overwriteLeadSource && CorpusApiRuntime.Stored(leadId)?.get("LeadSource") is { } source)
            {
                var patch = SchemaCatalog.NewSObject("Contact");
                patch.Id = contact.Id;
                patch.put("LeadSource", source);
                update(patch);
            }

            return contact;
        }

        private static SObject Existing(ID id, string type)
        {
            if (id == null) return null;
            var record = CorpusApiRuntime.Stored(id);
            if (record == null || record.ApiName != type) throw new DmlException("ConvertLead failed. First exception on row 0; first error: INVALID_CROSS_REFERENCE_KEY, invalid cross reference id: []");
            return record;
        }
    }

    public partial class LeadConvertResult
    {
        public List<Error> errors { get; set; } = new();
        public List<Error> getErrors() => errors ?? new List<Error>();
        public ID relatedPersonAccountId { get; set; }
        public ID getRelatedPersonAccountId() => relatedPersonAccountId;
    }

    // ---------- Cursors ----------

    public static Cursor getCursor(string query) => getCursorWithBinds(query, null, AccessLevel.SYSTEM_MODE);
    public static Cursor getCursor(string query, AccessLevel level) => getCursorWithBinds(query, null, level);
    public static Cursor getCursorWithBinds(string query, Map<string, object> binds, AccessLevel level) => new(queryWithBinds(query, binds, level));
    public static Cursor getCursor(IEnumerable<SObject> rows) => new(rows);
    public static Cursor getCursor(IEnumerable<SObject> rows, AccessLevel level) => new(rows);

    public class Cursor
    {
        private readonly SObject[] rows;

        internal Cursor(IEnumerable<SObject> source)
        {
            rows = source.ToArray();
            Limits.RecordCursor(rows.Length);
        }

        public int getNumRecords() => rows.Length;

        public List<SObject> fetch(int position, int count)
        {
            if (position < 0 || position > rows.Length || count < 0) throw new InvalidParameterValueException("Invalid cursor fetch position or count.");
            if (count > 2000) throw new InvalidParameterValueException("Fetch size cannot exceed 2000.");
            Limits.RecordCursorFetch();
            return new List<SObject>(rows.Skip(position).Take(count));
        }
    }

    public static PaginationCursor getPaginationCursor(string query) => getPaginationCursorWithBinds(query, null, AccessLevel.SYSTEM_MODE);
    public static PaginationCursor getPaginationCursor(string query, AccessLevel level) => getPaginationCursorWithBinds(query, null, level);
    public static PaginationCursor getPaginationCursorWithBinds(string query, Map<string, object> binds, AccessLevel level) => new(queryWithBinds(query, binds, level));

    public class PaginationCursor
    {
        private readonly SObject[] rows;

        internal PaginationCursor(IEnumerable<SObject> source)
        {
            rows = source.ToArray();
            Limits.RecordPaginationCursor(rows.Length);
        }

        public int getNumRecords() => rows.Length;

        public CursorFetchResult fetchPage(int start, int pageSize)
        {
            if (start < 0 || start > rows.Length || pageSize <= 0) throw new InvalidParameterValueException("Invalid page start or size.");
            Limits.RecordCursorFetch();
            var page = new List<SObject>(rows.Skip(start).Take(pageSize));
            return new CursorFetchResult(page, start + page.Count, start + page.Count >= rows.Length);
        }
    }

    public class CursorFetchResult
    {
        private readonly List<SObject> records;
        private readonly int next;
        private readonly bool done;
        internal CursorFetchResult(List<SObject> records, int next, bool done) { this.records = records; this.next = next; this.done = done; }
        public List<SObject> getRecords() => records;
        public int getNextIndex() => next;
        public bool isDone() => done;
        public int getNumDeletedRecords() => 0;
    }
}
