using AccessLevel = Apex.System.System.AccessLevel;
using Dml = Apex.System.SecurityEnforcement.Dml;

namespace Apex.System;

public partial class Database
{
    private static List<SObject> One(SObject record) => Wide22BDml.Single(record);
    private static List<SObject> ById(IEnumerable<ID> ids) => ids == null ? null : new List<SObject>(ids.Select(LocalDatabase.GetById));

    public static SaveResult insert(SObject record, AccessLevel accessLevel) => insert(record, AllOrNone(record, true), accessLevel);
    public static List<SaveResult> insert(List<SObject> records, AccessLevel accessLevel) => insert(records, true, accessLevel);
    public static SaveResult insert(SObject record, bool allOrNone, AccessLevel accessLevel) => insert(One(record), allOrNone, accessLevel).get(0);
    public static List<SaveResult> insert(List<SObject> records, bool allOrNone, AccessLevel accessLevel) =>
        SecurityEnforcement.Run(Dml.Insert, records, allOrNone, accessLevel, r => insert(r, allOrNone));
    public static SaveResult insert(SObject record, DMLOptions options, AccessLevel accessLevel) => insert(One(record), options, accessLevel).get(0);
    public static List<SaveResult> insert(List<SObject> records, DMLOptions options, AccessLevel accessLevel) =>
        SecurityEnforcement.Run(Dml.Insert, records, options == null || (options.OptAllOrNone ?? false), accessLevel, r => insert(r, options));

    public static SaveResult update(SObject record, AccessLevel accessLevel) => update(record, AllOrNone(record, true), accessLevel);
    public static List<SaveResult> update(List<SObject> records, AccessLevel accessLevel) => update(records, true, accessLevel);
    public static SaveResult update(SObject record, bool allOrNone, AccessLevel accessLevel) => update(One(record), allOrNone, accessLevel).get(0);
    public static List<SaveResult> update(List<SObject> records, bool allOrNone, AccessLevel accessLevel) =>
        SecurityEnforcement.Run(Dml.Update, records, allOrNone, accessLevel, r => update(r, allOrNone));
    public static SaveResult update(SObject record, DMLOptions options, AccessLevel accessLevel) => update(One(record), options, accessLevel).get(0);
    public static List<SaveResult> update(List<SObject> records, DMLOptions options, AccessLevel accessLevel) =>
        SecurityEnforcement.Run(Dml.Update, records, options == null || (options.OptAllOrNone ?? false), accessLevel, r => update(r, options));

    public static UpsertResult upsert(SObject record, AccessLevel accessLevel) => upsert(record, true, accessLevel);
    public static List<UpsertResult> upsert(List<SObject> records, AccessLevel accessLevel) => upsert(records, true, accessLevel);
    public static UpsertResult upsert(SObject record, bool allOrNone, AccessLevel accessLevel) => upsert(One(record), allOrNone, accessLevel).get(0);
    public static List<UpsertResult> upsert(List<SObject> records, bool allOrNone, AccessLevel accessLevel) =>
        SecurityEnforcement.Run(Dml.Upsert, records, allOrNone, accessLevel, r => upsert(r, allOrNone));
    public static UpsertResult upsert(SObject record, SObjectField field, AccessLevel accessLevel) => upsert(record, field, true, accessLevel);
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field, AccessLevel accessLevel) => upsert(records, field, true, accessLevel);
    public static UpsertResult upsert(SObject record, SObjectField field, bool allOrNone, AccessLevel accessLevel) => upsert(One(record), field, allOrNone, accessLevel).get(0);
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field, bool allOrNone, AccessLevel accessLevel) =>
        SecurityEnforcement.Run(Dml.Upsert, records ?? new List<SObject>(), allOrNone, accessLevel, r => upsert(r, field, allOrNone), field?.getDescribe()?.getName());

    public static DeleteResult delete(SObject record, AccessLevel accessLevel) => delete(record, true, accessLevel);
    public static List<DeleteResult> delete(List<SObject> records, AccessLevel accessLevel) => delete(records, true, accessLevel);
    public static DeleteResult delete(SObject record, bool allOrNone, AccessLevel accessLevel) => delete(One(record), allOrNone, accessLevel).get(0);
    public static List<DeleteResult> delete(List<SObject> records, bool allOrNone, AccessLevel accessLevel) =>
        SecurityEnforcement.Run(Dml.Delete, records, allOrNone, accessLevel, r => delete(r, allOrNone));
    public static DeleteResult delete(ID id, AccessLevel accessLevel) => delete(id, true, accessLevel);
    public static DeleteResult delete(ID id, bool allOrNone, AccessLevel accessLevel) => DeleteIds(new List<ID> { id }, allOrNone, accessLevel).get(0);
    public static List<DeleteResult> delete(List<ID> ids, AccessLevel accessLevel) => delete(ids, true, accessLevel);
    public static List<DeleteResult> delete(List<ID> ids, bool allOrNone, AccessLevel accessLevel) => DeleteIds(ids, allOrNone, accessLevel);

    public static UndeleteResult undelete(SObject record, AccessLevel accessLevel) => undelete(record, true, accessLevel);
    public static List<UndeleteResult> undelete(List<SObject> records, AccessLevel accessLevel) => undelete(records, true, accessLevel);
    public static UndeleteResult undelete(SObject record, bool allOrNone, AccessLevel accessLevel) => undelete(One(record), allOrNone, accessLevel).get(0);
    public static List<UndeleteResult> undelete(List<SObject> records, bool allOrNone, AccessLevel accessLevel) =>
        SecurityEnforcement.Run(Dml.Undelete, records, allOrNone, accessLevel, r => undelete(r, allOrNone));
    public static UndeleteResult undelete(ID id, AccessLevel accessLevel) => undelete(id, true, accessLevel);
    public static UndeleteResult undelete(ID id, bool allOrNone, AccessLevel accessLevel) => UndeleteIds(new List<ID> { id }, allOrNone, accessLevel).get(0);
    public static List<UndeleteResult> undelete(List<ID> ids, AccessLevel accessLevel) => undelete(ids, true, accessLevel);
    public static List<UndeleteResult> undelete(List<ID> ids, bool allOrNone, AccessLevel accessLevel) => UndeleteIds(ids, allOrNone, accessLevel);

    public static MergeResult merge(SObject master, SObject duplicate, AccessLevel accessLevel) => merge(master, duplicate, true, accessLevel);
    public static MergeResult merge(SObject master, ID duplicateId, AccessLevel accessLevel) => merge(master, duplicateId, true, accessLevel);
    public static MergeResult merge(SObject master, SObject duplicate, bool allOrNone, AccessLevel accessLevel) => merge(master, One(duplicate), allOrNone, accessLevel).get(0);
    public static MergeResult merge(SObject master, ID duplicateId, bool allOrNone, AccessLevel accessLevel) => merge(master, LocalDatabase.GetById(duplicateId), allOrNone, accessLevel);
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates, AccessLevel accessLevel) => merge(master, duplicates, true, accessLevel);
    public static List<MergeResult> merge(SObject master, List<ID> duplicateIds, AccessLevel accessLevel) => merge(master, duplicateIds, true, accessLevel);
    public static List<MergeResult> merge(SObject master, List<ID> duplicateIds, bool allOrNone, AccessLevel accessLevel) => merge(master, ById(duplicateIds), allOrNone, accessLevel);
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates, bool allOrNone, AccessLevel accessLevel)
    {
        if (SecurityEnforcement.Merge(master, accessLevel, allOrNone) is { } denied)
        {
            var failed = new MergeResult { success = false, mergedId = master.Id };
            failed.errors.add(denied);
            return new List<MergeResult> { failed };
        }

        return merge(master, duplicates, allOrNone);
    }

    public static QueryLocator getQueryLocator(string query, AccessLevel accessLevel)
    {
        using var sharing = SharingRuntime.Enter(query, accessLevel);
        var stripped = SecurityEnforcement.Prepare(query, accessLevel);
        return ReferenceEquals(stripped, query) && accessLevel != AccessLevel.USER_MODE
            ? new QueryLocator(query).Counted()
            : new QueryLocator(query, () => queryWithBinds(stripped, null, AccessLevel.SYSTEM_MODE)).Counted();
    }
}
