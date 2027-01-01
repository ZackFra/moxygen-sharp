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
    public static void updateAsUser<T>(T record) where T : SObject => update(Checked(Dml.Update, record));
    public static void updateAsUser<T>(Apex.System.List<T> records) where T : SObject => update(Checked(Dml.Update, records));
    public static void updateAsUser<T>(QueryList<T> records) where T : SObject => updateAsUser((Apex.System.List<T>)records);
    public static void deleteAsUser<T>(T record) where T : SObject => delete(Checked(Dml.Delete, record));
    public static void deleteAsUser<T>(Apex.System.List<T> records) where T : SObject => delete(Checked(Dml.Delete, records));
    public static void deleteAsUser<T>(QueryList<T> records) where T : SObject => deleteAsUser((Apex.System.List<T>)records);
    public static void undeleteAsUser<T>(T record) where T : SObject => undelete(Checked(Dml.Undelete, record));
    public static void undeleteAsUser<T>(Apex.System.List<T> records) where T : SObject => undelete(Checked(Dml.Undelete, records));
    public static void undeleteAsUser<T>(QueryList<T> records) where T : SObject => undeleteAsUser((Apex.System.List<T>)records);
    public static void upsertAsUser<T>(T record) where T : SObject => upsert(Checked(Dml.Upsert, record));
    public static void upsertAsUser<T>(Apex.System.List<T> records) where T : SObject => upsert(Checked(Dml.Upsert, records));
    public static void upsertAsUser<T>(QueryList<T> records) where T : SObject => upsertAsUser((Apex.System.List<T>)records);
    public static void upsertAsUser<T>(T record, string key) where T : SObject => upsert(Checked(Dml.Upsert, record, key), key);
    public static void upsertAsUser<T>(Apex.System.List<T> records, string key) where T : SObject => upsert(Checked(Dml.Upsert, records, key), key);
    public static void upsertAsUser<T>(QueryList<T> records, string key) where T : SObject => upsertAsUser((Apex.System.List<T>)records, key);
    public static void mergeAsUser(SObject master, SObject duplicate) => merge(Checked(Dml.Merge, master), duplicate);
    public static void mergeAsUser(SObject master, ID duplicate) => merge(Checked(Dml.Merge, master), duplicate);
    public static void mergeAsUser<T>(SObject master, Apex.System.List<T> duplicates) where T : SObject => merge(Checked(Dml.Merge, master), duplicates);
    public static void mergeAsUser(SObject master, Apex.System.List<ID> duplicates) => merge(Checked(Dml.Merge, master), duplicates);
}
