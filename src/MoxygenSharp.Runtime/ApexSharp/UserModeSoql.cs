using Apex.System;
using Dml = Apex.System.SecurityEnforcement.Dml;

namespace Apex.ApexSharp;

// Targets of `insert as user` and the other user-mode DML statements.
public static partial class Soql
{
    private static T Checked<T>(Dml dml, T record, string key = null) where T : SObject
    {
        SecurityEnforcement.Statement(dml, new SObject[] { record }, key);
        return record;
    }

    private static Apex.System.List<T> Checked<T>(Dml dml, Apex.System.List<T> records, string key = null) where T : SObject
    {
        SecurityEnforcement.Statement(dml, records, key);
        return records;
    }

    public static void insertAsUser<T>(T record) where T : SObject => insert(Checked(Dml.Insert, record));
    public static void insertAsUser<T>(Apex.System.List<T> records) where T : SObject => insert(Checked(Dml.Insert, records));
    public static void insertAsUser<T>(QueryList<T> records) where T : SObject => insertAsUser((Apex.System.List<T>)records);
    public static void updateAsUser<T>(T record) where T : SObject { var checkedRows = Checked(Dml.Update, record); using var sharing = SharingRuntime.EnterUser(); update(checkedRows); }
    public static void updateAsUser<T>(Apex.System.List<T> records) where T : SObject { var checkedRows = Checked(Dml.Update, records); using var sharing = SharingRuntime.EnterUser(); update(checkedRows); }
    public static void updateAsUser<T>(QueryList<T> records) where T : SObject => updateAsUser((Apex.System.List<T>)records);
    public static void deleteAsUser<T>(T record) where T : SObject { var checkedRows = Checked(Dml.Delete, record); using var sharing = SharingRuntime.EnterUser(); delete(checkedRows); }
    public static void deleteAsUser<T>(Apex.System.List<T> records) where T : SObject { var checkedRows = Checked(Dml.Delete, records); using var sharing = SharingRuntime.EnterUser(); delete(checkedRows); }
    public static void deleteAsUser<T>(QueryList<T> records) where T : SObject => deleteAsUser((Apex.System.List<T>)records);
    public static void undeleteAsUser<T>(T record) where T : SObject { var checkedRows = Checked(Dml.Undelete, record); using var sharing = SharingRuntime.EnterUser(); undelete(checkedRows); }
    public static void undeleteAsUser<T>(Apex.System.List<T> records) where T : SObject { var checkedRows = Checked(Dml.Undelete, records); using var sharing = SharingRuntime.EnterUser(); undelete(checkedRows); }
    public static void undeleteAsUser<T>(QueryList<T> records) where T : SObject => undeleteAsUser((Apex.System.List<T>)records);
    public static void upsertAsUser<T>(T record) where T : SObject { var checkedRows = Checked(Dml.Upsert, record); using var sharing = SharingRuntime.EnterUser(); upsert(checkedRows); }
    public static void upsertAsUser<T>(Apex.System.List<T> records) where T : SObject { var checkedRows = Checked(Dml.Upsert, records); using var sharing = SharingRuntime.EnterUser(); upsert(checkedRows); }
    public static void upsertAsUser<T>(QueryList<T> records) where T : SObject => upsertAsUser((Apex.System.List<T>)records);
    public static void upsertAsUser<T>(T record, string key) where T : SObject { var checkedRows = Checked(Dml.Upsert, record, key); using var sharing = SharingRuntime.EnterUser(); upsert(checkedRows, key); }
    public static void upsertAsUser<T>(Apex.System.List<T> records, string key) where T : SObject { var checkedRows = Checked(Dml.Upsert, records, key); using var sharing = SharingRuntime.EnterUser(); upsert(checkedRows, key); }
    public static void upsertAsUser<T>(QueryList<T> records, string key) where T : SObject => upsertAsUser((Apex.System.List<T>)records, key);
    public static void mergeAsUser(SObject master, SObject duplicate) { var checkedRows = Checked(Dml.Merge, master); using var sharing = SharingRuntime.EnterUser(); merge(checkedRows, duplicate); }
    public static void mergeAsUser(SObject master, ID duplicate) { var checkedRows = Checked(Dml.Merge, master); using var sharing = SharingRuntime.EnterUser(); merge(checkedRows, duplicate); }
    public static void mergeAsUser<T>(SObject master, Apex.System.List<T> duplicates) where T : SObject { var checkedRows = Checked(Dml.Merge, master); using var sharing = SharingRuntime.EnterUser(); merge(checkedRows, duplicates); }
    public static void mergeAsUser(SObject master, Apex.System.List<ID> duplicates) { var checkedRows = Checked(Dml.Merge, master); using var sharing = SharingRuntime.EnterUser(); merge(checkedRows, duplicates); }
}
