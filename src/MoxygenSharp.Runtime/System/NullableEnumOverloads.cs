using Apex.System;
using AccessLevel = Apex.System.System.AccessLevel;
using Results = Apex.System.List<Apex.System.List<Apex.System.SObject>>;

// Overloads that accept the nullable enums user Apex declares.

namespace Apex.System
{
public partial class Database
{
    public static QueryRows query(string query_, AccessLevel? accessLevel) => query(query_, ApexEnumMethods.Required(accessLevel));
    public static QueryRows queryWithBinds(string query, Map<string, object> binds, AccessLevel? accessLevel) => queryWithBinds(query, binds, ApexEnumMethods.Required(accessLevel));
    public static int countQuery(string query, AccessLevel? accessLevel) => countQuery(query, ApexEnumMethods.Required(accessLevel));
    public static int countQueryWithBinds(string query, Map<string, object> binds, AccessLevel? accessLevel) => countQueryWithBinds(query, binds, ApexEnumMethods.Required(accessLevel));
    public static QueryLocator getQueryLocatorWithBinds(string query, Map<string, object> binds, AccessLevel? accessLevel) => getQueryLocatorWithBinds(query, binds, ApexEnumMethods.Required(accessLevel));
    public static QueryLocator getQueryLocator(IEnumerable<SObject> rows, AccessLevel? accessLevel) => getQueryLocator(rows, ApexEnumMethods.Required(accessLevel));
    public static SaveResult insert(SObject record, AccessLevel? accessLevel) => insert(record, ApexEnumMethods.Required(accessLevel));
    public static List<SaveResult> insert(List<SObject> records, AccessLevel? accessLevel) => insert(records, ApexEnumMethods.Required(accessLevel));
    public static SaveResult insert(SObject record, bool allOrNone, AccessLevel? accessLevel) => insert(record, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<SaveResult> insert(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => insert(records, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static SaveResult insert(SObject record, DMLOptions options, AccessLevel? accessLevel) => insert(record, options, ApexEnumMethods.Required(accessLevel));
    public static List<SaveResult> insert(List<SObject> records, DMLOptions options, AccessLevel? accessLevel) => insert(records, options, ApexEnumMethods.Required(accessLevel));
    public static SaveResult update(SObject record, AccessLevel? accessLevel) => update(record, ApexEnumMethods.Required(accessLevel));
    public static List<SaveResult> update(List<SObject> records, AccessLevel? accessLevel) => update(records, ApexEnumMethods.Required(accessLevel));
    public static SaveResult update(SObject record, bool allOrNone, AccessLevel? accessLevel) => update(record, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<SaveResult> update(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => update(records, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static SaveResult update(SObject record, DMLOptions options, AccessLevel? accessLevel) => update(record, options, ApexEnumMethods.Required(accessLevel));
    public static List<SaveResult> update(List<SObject> records, DMLOptions options, AccessLevel? accessLevel) => update(records, options, ApexEnumMethods.Required(accessLevel));
    public static UpsertResult upsert(SObject record, AccessLevel? accessLevel) => upsert(record, ApexEnumMethods.Required(accessLevel));
    public static List<UpsertResult> upsert(List<SObject> records, AccessLevel? accessLevel) => upsert(records, ApexEnumMethods.Required(accessLevel));
    public static UpsertResult upsert(SObject record, bool allOrNone, AccessLevel? accessLevel) => upsert(record, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<UpsertResult> upsert(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => upsert(records, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static UpsertResult upsert(SObject record, SObjectField field, AccessLevel? accessLevel) => upsert(record, field, ApexEnumMethods.Required(accessLevel));
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field, AccessLevel? accessLevel) => upsert(records, field, ApexEnumMethods.Required(accessLevel));
    public static UpsertResult upsert(SObject record, SObjectField field, bool allOrNone, AccessLevel? accessLevel) => upsert(record, field, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<UpsertResult> upsert(List<SObject> records, SObjectField field, bool allOrNone, AccessLevel? accessLevel) => upsert(records, field, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static DeleteResult delete(SObject record, AccessLevel? accessLevel) => delete(record, ApexEnumMethods.Required(accessLevel));
    public static List<DeleteResult> delete(List<SObject> records, AccessLevel? accessLevel) => delete(records, ApexEnumMethods.Required(accessLevel));
    public static DeleteResult delete(SObject record, bool allOrNone, AccessLevel? accessLevel) => delete(record, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<DeleteResult> delete(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => delete(records, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static DeleteResult delete(ID id, AccessLevel? accessLevel) => delete(id, ApexEnumMethods.Required(accessLevel));
    public static DeleteResult delete(ID id, bool allOrNone, AccessLevel? accessLevel) => delete(id, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<DeleteResult> delete(List<ID> ids, AccessLevel? accessLevel) => delete(ids, ApexEnumMethods.Required(accessLevel));
    public static List<DeleteResult> delete(List<ID> ids, bool allOrNone, AccessLevel? accessLevel) => delete(ids, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static UndeleteResult undelete(SObject record, AccessLevel? accessLevel) => undelete(record, ApexEnumMethods.Required(accessLevel));
    public static List<UndeleteResult> undelete(List<SObject> records, AccessLevel? accessLevel) => undelete(records, ApexEnumMethods.Required(accessLevel));
    public static UndeleteResult undelete(SObject record, bool allOrNone, AccessLevel? accessLevel) => undelete(record, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<UndeleteResult> undelete(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => undelete(records, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static UndeleteResult undelete(ID id, AccessLevel? accessLevel) => undelete(id, ApexEnumMethods.Required(accessLevel));
    public static UndeleteResult undelete(ID id, bool allOrNone, AccessLevel? accessLevel) => undelete(id, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<UndeleteResult> undelete(List<ID> ids, AccessLevel? accessLevel) => undelete(ids, ApexEnumMethods.Required(accessLevel));
    public static List<UndeleteResult> undelete(List<ID> ids, bool allOrNone, AccessLevel? accessLevel) => undelete(ids, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static MergeResult merge(SObject master, SObject duplicate, AccessLevel? accessLevel) => merge(master, duplicate, ApexEnumMethods.Required(accessLevel));
    public static MergeResult merge(SObject master, ID duplicateId, AccessLevel? accessLevel) => merge(master, duplicateId, ApexEnumMethods.Required(accessLevel));
    public static MergeResult merge(SObject master, SObject duplicate, bool allOrNone, AccessLevel? accessLevel) => merge(master, duplicate, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static MergeResult merge(SObject master, ID duplicateId, bool allOrNone, AccessLevel? accessLevel) => merge(master, duplicateId, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates, AccessLevel? accessLevel) => merge(master, duplicates, ApexEnumMethods.Required(accessLevel));
    public static List<MergeResult> merge(SObject master, List<ID> duplicateIds, AccessLevel? accessLevel) => merge(master, duplicateIds, ApexEnumMethods.Required(accessLevel));
    public static List<MergeResult> merge(SObject master, List<ID> duplicateIds, bool allOrNone, AccessLevel? accessLevel) => merge(master, duplicateIds, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static List<MergeResult> merge(SObject master, List<SObject> duplicates, bool allOrNone, AccessLevel? accessLevel) => merge(master, duplicates, allOrNone, ApexEnumMethods.Required(accessLevel));
    public static QueryLocator getQueryLocator(string query, AccessLevel? accessLevel) => getQueryLocator(query, ApexEnumMethods.Required(accessLevel));
    public static SaveResult insertImmediate(SObject record, AccessLevel? level) => insertImmediate(record, ApexEnumMethods.Required(level));
    public static List<SaveResult> insertImmediate(List<SObject> records, AccessLevel? level) => insertImmediate(records, ApexEnumMethods.Required(level));
    public static SaveResult updateImmediate(SObject record, AccessLevel? level) => updateImmediate(record, ApexEnumMethods.Required(level));
    public static List<SaveResult> updateImmediate(List<SObject> records, AccessLevel? level) => updateImmediate(records, ApexEnumMethods.Required(level));
    public static DeleteResult deleteImmediate(SObject record, AccessLevel? level) => deleteImmediate(record, ApexEnumMethods.Required(level));
    public static List<DeleteResult> deleteImmediate(List<SObject> records, AccessLevel? level) => deleteImmediate(records, ApexEnumMethods.Required(level));
    public static LeadConvertResult convertLead(LeadConvert request, AccessLevel? level) => convertLead(request, ApexEnumMethods.Required(level));
    public static List<LeadConvertResult> convertLead(List<LeadConvert> requests, bool allOrNone, AccessLevel? level) => convertLead(requests, allOrNone, ApexEnumMethods.Required(level));
    public static Cursor getCursor(string query, AccessLevel? level) => getCursor(query, ApexEnumMethods.Required(level));
    public static Cursor getCursorWithBinds(string query, Map<string, object> binds, AccessLevel? level) => getCursorWithBinds(query, binds, ApexEnumMethods.Required(level));
    public static Cursor getCursor(IEnumerable<SObject> rows, AccessLevel? level) => getCursor(rows, ApexEnumMethods.Required(level));
    public static PaginationCursor getPaginationCursor(string query, AccessLevel? level) => getPaginationCursor(query, ApexEnumMethods.Required(level));
    public static PaginationCursor getPaginationCursorWithBinds(string query, Map<string, object> binds, AccessLevel? level) => getPaginationCursorWithBinds(query, binds, ApexEnumMethods.Required(level));
}

public static partial class EventBus
{
    public static Database.SaveResult publishWithAccessLevel(SObject eventRecord, AccessLevel? level) => publishWithAccessLevel(eventRecord, ApexEnumMethods.Required(level));
    public static List<Database.SaveResult> publishWithAccessLevel(List<SObject> eventRecords, AccessLevel? level) => publishWithAccessLevel(eventRecords, ApexEnumMethods.Required(level));
}

public partial class Schema
{
    public static List<DescribeSObjectResult> describeSObjects(IEnumerable<string> sObjectTypes, SObjectDescribeOptions? options) => describeSObjects(sObjectTypes, ApexEnumMethods.Required(options));
}

public partial class SObjectType
{
    public DescribeSObjectResult getDescribe(SObjectDescribeOptions? options) => getDescribe(ApexEnumMethods.Required(options));
}

public static partial class Security
{
    public static SObjectAccessDecision stripInaccessible(AccessType? accessType, List<SObject> records) => stripInaccessible((accessType ?? throw new NullPointerException("Argument cannot be null.")), records);
    public static SObjectAccessDecision stripInaccessible(AccessType? accessType, List<SObject> records, bool enforceRootObjectCRUD) => stripInaccessible((accessType ?? throw new NullPointerException("Argument cannot be null.")), records, enforceRootObjectCRUD);
}

public partial class System
{
    public static void debug(LoggingLevel? level, object value) => debug(level ?? throw new NullPointerException("Argument 1 cannot be null"), value);
}
}

namespace Apex.ApexSharp
{
public static partial class Search
{
    public static Results query(string sosl, AccessLevel? accessLevel) => query(sosl, Sosl.Level(sosl, accessLevel));
    public static SearchResults find(string sosl, AccessLevel? accessLevel) => find(sosl, Sosl.Level(sosl, accessLevel));
}

public static partial class Soql
{
    public static Results dynamicSearch(string sosl, AccessLevel? level, object scope, params object[] locals) => dynamicSearch(sosl, Sosl.Level(sosl, level), scope, locals);
    public static Search.SearchResults dynamicFind(string sosl, AccessLevel? level, object scope, params object[] locals) => dynamicFind(sosl, Sosl.Level(sosl, level), scope, locals);
    public static QueryRows dynamicQuery(string soql, AccessLevel? level, object scope, params object[] locals) => dynamicQuery(soql, ApexEnumMethods.Required(level), scope, locals);
    public static int dynamicCount(string soql, AccessLevel? level, object scope, params object[] locals) => dynamicCount(soql, ApexEnumMethods.Required(level), scope, locals);
    public static Database.QueryLocator dynamicLocator(string soql, AccessLevel? level, object scope, params object[] locals) => dynamicLocator(soql, ApexEnumMethods.Required(level), scope, locals);
    public static Database.QueryLocator dynamicLocator(IEnumerable<SObject> rows, AccessLevel? level, object scope, params object[] locals) => dynamicLocator(rows, ApexEnumMethods.Required(level), scope, locals);
    public static Database.QueryLocator queryLocator(AccessLevel? accessLevel, string soql, params object[] parameters) => queryLocator(ApexEnumMethods.Required(accessLevel), soql, parameters);
}
}
