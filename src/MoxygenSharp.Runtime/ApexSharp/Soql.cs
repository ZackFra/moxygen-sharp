using System.Text.RegularExpressions;
using Apex.System;

namespace Apex.ApexSharp;

public static partial class Soql
{
    private static readonly Regex BindRegex = new(@":\s*([A-Za-z_][\w\.]*)", RegexOptions.Compiled);

    public static QueryList<T> query<T>(string soql, params object[] parameters) where T : SObject
    {
        using var sharing = SharingRuntime.Enter(soql, Apex.System.System.AccessLevel.SYSTEM_MODE);
        soql = StripAccessClauses(soql);
        var binds = BuildBinds(ref soql, parameters);
        Wide16BSoql.CheckCounts(soql, binds);
        var records = binds.size() == 0
            ? Database.query(soql)
            : Database.queryWithBinds(soql, binds, Apex.System.System.AccessLevel.SYSTEM_MODE);
        SObject.TrackSelected(soql, records);
        var typed = new QueryList<T>();
        foreach (var record in records)
        {
            typed.add(record as T ?? (T)(object)record);
        }

        return typed;
    }

    public static Apex.System.List<AggregateResult> queryAggregate(string soql, params object[] parameters)
    {
        using var sharing = SharingRuntime.Enter(soql, Apex.System.System.AccessLevel.SYSTEM_MODE);
        soql = StripAccessClauses(soql);
        var binds = BuildBinds(ref soql, parameters);
        Wide16BSoql.CheckCounts(soql, binds);
        return binds.size() == 0
            ? Database.aggregateQuery(soql)
            : Database.aggregateQueryWithBinds(soql, binds);
    }

    public static int countQuery(string soql, params object[] parameters)
    {
        using var sharing = SharingRuntime.Enter(soql, Apex.System.System.AccessLevel.SYSTEM_MODE);
        soql = SecurityEnforcement.Prepare(soql, Apex.System.System.AccessLevel.SYSTEM_MODE, true);
        var binds = BuildBinds(ref soql, parameters);
        W24MCheckCount(soql);
        Wide16BSoql.CheckCounts(soql, binds);
        return binds.size() == 0
            ? Database.countQuery(soql)
            : Database.countQueryWithBinds(soql, binds, Apex.System.System.AccessLevel.SYSTEM_MODE);
    }

    private static T Present<T>(T record) where T : SObject => record ?? throw new NullPointerException(ApexExceptions.NullMessage);

    public static void insert<T>(T record) where T : SObject => Database.insert(Present(record));
    public static void insert<T>(Apex.System.List<T> records) where T : SObject => Database.insert(ToSObjects(records));
    public static void update<T>(T record) where T : SObject => Database.update(Present(record));
    public static void update<T>(Apex.System.List<T> records) where T : SObject => Database.update(ToSObjects(records?.Writable()));
    public static void delete<T>(T record) where T : SObject => Database.delete(Present(record));
    public static void delete<T>(Apex.System.List<T> records) where T : SObject => Database.delete(ToSObjects(records?.Writable()));
    public static void undelete<T>(T record) where T : SObject => Database.undelete(record, true);
    public static void undelete<T>(Apex.System.List<T> records) where T : SObject => Database.undelete(ToSObjects(records), true);
    public static void upsert<T>(T record) where T : SObject => Database.upsert(Upsertable(record));
    public static void upsert<T>(T record, string externalIdField) where T : SObject => Database.upsert(Upsertable(record), externalIdField);
    public static void upsert<T>(Apex.System.List<T> records) where T : SObject => Database.upsert(ToSObjects(records));
    public static void upsert<T>(Apex.System.List<T> records, string externalIdField) where T : SObject
        => Database.upsert(ToSObjects(records), externalIdField, true);

    public static QueryList<T> Query<T>(string soql, params object[] parameters) where T : SObject => query<T>(soql, parameters);
    public static void Insert<T>(T record) where T : SObject => insert(record);
    public static void Update<T>(T record) where T : SObject => update(record);
    public static void Delete<T>(T record) where T : SObject => delete(record);

    private static Apex.System.List<SObject> ToSObjects<T>(Apex.System.List<T> records) where T : SObject
    {
        var list = new Apex.System.List<SObject>();
        foreach (var record in records) list.add(record);
        return list;
    }

    private static string StripAccessClauses(string soql)
    {
        if (string.IsNullOrEmpty(soql))
        {
            return soql;
        }

        return SecurityEnforcement.Strip(soql);
    }

    private static Map<string, object> BuildBinds(ref string soql, object[] parameters)
    {
        var binds = new Map<string, object>();
        if (parameters == null || parameters.Length == 0 || string.IsNullOrEmpty(soql))
        {
            return binds;
        }

        var names = BindRegex.Matches(MaskLiterals(soql));
        var rewritten = soql;
        for (var i = names.Count - 1; i >= 0; i--)
        {
            if (i >= parameters.Length)
            {
                continue;
            }

            var safe = "p" + i;
            if (parameters[i] is W24MNullSet && W24MNullFilter(rewritten, names[i]) is { } filter)
            {
                rewritten = filter;
                continue;
            }
            rewritten = rewritten.Substring(0, names[i].Index) + ":" + safe + rewritten.Substring(names[i].Index + names[i].Length);
            binds.put(safe, ApexBoxing.UnboxDeep(parameters[i] is W24MNullSet ? null : parameters[i]));
        }

        soql = rewritten;
        return binds;
    }
}
