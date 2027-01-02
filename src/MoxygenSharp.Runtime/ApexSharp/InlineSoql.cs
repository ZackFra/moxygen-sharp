using Apex.System;

namespace Apex.ApexSharp;

public static partial class Soql
{
    private const int ForLoopBatchSize = 200;

    public static T queryOne<T>(string soql, params object[] parameters) where T : SObject => Single(query<T>(soql, parameters));

    public static T queryOneOrNull<T>(string soql, params object[] parameters) where T : SObject => SingleOrNull(query<T>(soql, parameters));

    public static T single<T>(QueryRows rows) where T : SObject => (T)Single<SObject>(rows);

    public static AggregateResult queryAggregateOne(string soql, params object[] parameters) => Single(queryAggregate(soql, parameters));

    public static AggregateResult queryAggregateOneOrNull(string soql, params object[] parameters) => SingleOrNull(queryAggregate(soql, parameters));

    public static Database.QueryLocator queryLocator(string soql, params object[] parameters) =>
        queryLocator(Apex.System.System.AccessLevel.SYSTEM_MODE, soql, parameters);

    public static Database.QueryLocator queryLocator(Apex.System.System.AccessLevel accessLevel, string soql, params object[] parameters)
    {
        var original = soql;
        using var sharing = SharingRuntime.Enter(soql, accessLevel);
        soql = SecurityEnforcement.Prepare(soql, accessLevel);
        accessLevel = Apex.System.System.AccessLevel.SYSTEM_MODE;
        var binds = BuildBinds(ref soql, parameters);
        return new Database.QueryLocator(original, () => Database.queryWithBinds(soql, binds, accessLevel)).Counted();
    }

    public static Apex.System.List<Apex.System.List<T>> batches<T>(Apex.System.List<T> rows) => Chunk(rows, row => row);

    public static Apex.System.List<Apex.System.List<TTarget>> batchesAs<TTarget, TSource>(Apex.System.List<TSource> rows) =>
        Chunk(rows, row => (TTarget)(object)row);

    public static void insert<T>(QueryList<T> records) where T : SObject => insert((Apex.System.List<T>)records);
    public static void update<T>(QueryList<T> records) where T : SObject => update((Apex.System.List<T>)records);
    public static void delete<T>(QueryList<T> records) where T : SObject => delete((Apex.System.List<T>)records);
    public static void undelete<T>(QueryList<T> records) where T : SObject => undelete((Apex.System.List<T>)records);
    public static void upsert<T>(QueryList<T> records) where T : SObject => upsert((Apex.System.List<T>)records);
    public static void upsert<T>(QueryList<T> records, string externalIdField) where T : SObject => upsert((Apex.System.List<T>)records, externalIdField);

    private static Apex.System.List<Apex.System.List<TTarget>> Chunk<TTarget, TSource>(Apex.System.List<TSource> rows, Func<TSource, TTarget> convert)
    {
        var result = new Apex.System.List<Apex.System.List<TTarget>>();
        for (var start = 0; start < rows.Count; start += ForLoopBatchSize)
        {
            var chunk = new Apex.System.List<TTarget>();
            for (var i = start; i < rows.Count && i < start + ForLoopBatchSize; i++)
            {
                chunk.add(convert(rows[i]));
            }

            result.add(chunk);
        }

        return result;
    }

    private static T Single<T>(Apex.System.List<T> rows)
    {
        if (rows.Count == 0)
        {
            throw new QueryException("List has no rows for assignment to SObject");
        }

        return SingleOrNull(rows);
    }

    private static T SingleOrNull<T>(Apex.System.List<T> rows)
    {
        if (rows.Count > 1)
        {
            throw new QueryException("List has more than 1 row for assignment to SObject");
        }

        return rows.Count == 0 ? default : rows[0];
    }

    // Blanks quoted literals so colons inside them are not treated as binds.
    private static string MaskLiterals(string soql)
    {
        if (soql.IndexOf('\'') < 0)
        {
            return soql;
        }

        var chars = soql.ToCharArray();
        var inLiteral = false;
        for (var i = 0; i < chars.Length; i++)
        {
            if (inLiteral && chars[i] == '\\' && i + 1 < chars.Length)
            {
                chars[i++] = ' ';
                chars[i] = ' ';
            }
            else if (chars[i] == '\'')
            {
                inLiteral = !inLiteral;
            }
            else if (inLiteral)
            {
                chars[i] = ' ';
            }
        }

        return new string(chars);
    }
}

public static class ApexNullSafe
{
    // Apex primitives are nullable; this transpiler maps them to C# value types.
    public static int Value(int? value) => value.GetValueOrDefault();
    public static long Value(long? value) => value.GetValueOrDefault();
    public static decimal Value(decimal? value) => value.GetValueOrDefault();
    public static double Value(double? value) => value.GetValueOrDefault();
    public static bool Value(bool? value) => value.GetValueOrDefault();
}
