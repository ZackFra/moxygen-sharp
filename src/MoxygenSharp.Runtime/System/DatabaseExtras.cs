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
        emptyRecycleBin(new List<ID>((records ?? throw new NullPointerException("Attempt to de-reference a null object")).Select(r => r?.Id)));

    public static List<EmptyRecycleBinResult> emptyRecycleBin(List<ID> ids)
    {
        CheckRecycleBin(ids);
        if (ids.Count > 10000) throw new LimitException("Too many records for emptyRecycleBin: " + ids.Count);
        Limits.recordDml(ids.Count);
        var results = new List<EmptyRecycleBinResult>();
        foreach (var id in ids)
        {
            var result = new EmptyRecycleBinResult { id = id };
            if (DataCompatRuntime.InRecycleBin(id))
            {
                foreach (var child in DataCompatRuntime.TakeCascaded(id)) DataCompatRuntime.EmptyFromBin(child);
                DataCompatRuntime.EmptyFromBin(id);
                result.success = true;
            }
            else
            {
                result.errors.add(new Error { statusCode = "INVALID_ID_FIELD", message = "invalid record id; no recycle bin entry found" });
            }

            results.add(result);
        }

        return results;
    }

    public static void releaseSavepoint(Savepoint savepoint)
    {
        Unwind(savepoint, true);
        Limits.recordDml(0);
        savepoint.State = null;
    }

    public static SaveResult insertImmediate(SObject record) => insert(record);
    public static List<SaveResult> insertImmediate(List<SObject> records) => insert(records);
    public static SaveResult insertImmediate(SObject record, AccessLevel level) => insert(record, level);
    public static List<SaveResult> insertImmediate(List<SObject> records, AccessLevel level) => insert(records, level);
    public static SaveResult updateImmediate(SObject record) => update(record);
    public static List<SaveResult> updateImmediate(List<SObject> records) => update(records);
    public static SaveResult updateImmediate(SObject record, AccessLevel level) => update(record, level);
    public static List<SaveResult> updateImmediate(List<SObject> records, AccessLevel level) => update(records, level);
    public static DeleteResult deleteImmediate(SObject record) => delete(record);
    public static List<DeleteResult> deleteImmediate(List<SObject> records) => delete(records);
    public static DeleteResult deleteImmediate(SObject record, AccessLevel level) => delete(record, level);
    public static List<DeleteResult> deleteImmediate(List<SObject> records, AccessLevel level) => delete(records, level);

    // ---------- Lead conversion ----------

    public static LeadConvertResult convertLead(LeadConvert request, bool allOrNone) => convertLead(new List<LeadConvert> { request }, allOrNone).get(0);
    public static List<LeadConvertResult> convertLead(List<LeadConvert> requests) => convertLead(requests, true);
    public static LeadConvertResult convertLead(LeadConvert request, AccessLevel level) => convertLead(new List<LeadConvert> { request }, true, level).get(0);
    public static List<LeadConvertResult> convertLead(List<LeadConvert> requests, bool allOrNone, AccessLevel level)
    {
        if (level == AccessLevel.USER_MODE && requests != null && SecurityRuntime.Current() is { } grant)
        {
            foreach (var request in requests)
            {
                if (request == null) continue;
                Require(grant, "Lead", AccessOp.Edit);
                Require(grant, "Account", request.getAccountId() == null ? AccessOp.Create : AccessOp.Edit);
                Require(grant, "Contact", request.getContactId() == null ? AccessOp.Create : AccessOp.Edit);
                if (!request.isDoNotCreateOpportunity()) Require(grant, "Opportunity", request.getOpportunityId() == null ? AccessOp.Create : AccessOp.Edit);
            }
        }

        return convertLead(requests, allOrNone);
    }

    private static void Require(SecurityRuntime.Grant grant, string target, AccessOp op)
    {
        if (!SecurityRuntime.Can(grant, target, op)) throw new SecurityException($"Access to entity '{target}' denied");
    }

    public partial class LeadConvert
    {
        public ID accountId, contactId, ownerId, opportunityId, relatedPersonAccountId;
        public string opportunityName;
        public bool overwriteLeadSource, sendNotificationEmail, bypassAccountDedupe, bypassContactDedupe;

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
    public static Cursor getCursorWithBinds(string query, Map<string, object> binds, AccessLevel level) => OpenCursor(query, binds, level);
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

        public List<SObject> fetch(int? position, int? count) =>
            fetch(position ?? throw new NullPointerException("Attempt to de-reference a null object"), count ?? throw new NullPointerException("Attempt to de-reference a null object"));

        public List<SObject> fetch(int position, int count)
        {
            if (position < 0) throw new InvalidParameterValueException("Start position cannot be a negative value: " + position);
            if (count < 0) throw new InvalidParameterValueException("Fetch size cannot be a negative value: " + count);
            if (count > 2000) throw new InvalidParameterValueException("Fetch size cannot exceed 2000");
            if ((long)position + count > rows.Length) throw new InvalidParameterValueException("Fetch beyond bound detected: " + ((long)position + count));
            Limits.RecordCursorFetch();
            Limits.recordQuery(count);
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
