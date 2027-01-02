using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Apex.System;
using AccessLevel = Apex.System.System.AccessLevel;

namespace Apex.ApexSharp;

public static partial class Soql
{
    public static QueryList<T> strict<T>(QueryList<T> rows)
    {
        rows.Strict = true;
        return rows;
    }

    public static QueryList<AggregateResult> aggregates(string soql, params object[] parameters) =>
        strict(new QueryList<AggregateResult>(queryAggregate(soql, parameters)));

    public static AggregateResult aggregateOne(QueryRows rows) => Single<AggregateResult>(rows);

    public static void merge(SObject master, SObject duplicate) => Database.merge(master, duplicate);
    public static void merge(SObject master, ID duplicate) => Database.merge(master, duplicate);
    public static void merge<T>(SObject master, Apex.System.List<T> duplicates) where T : SObject => Database.merge(master, ToSObjects(duplicates), true);
    public static void merge(SObject master, Apex.System.List<ID> duplicates) =>
        Database.merge(master, new Apex.System.List<SObject>(duplicates.Select(LocalDatabase.GetById)), true);

    public static QueryRows dynamicQuery(string soql, object scope, params object[] locals) =>
        dynamicQuery(soql, AccessLevel.SYSTEM_MODE, scope, locals);

    public static QueryRows dynamicQuery(string soql, AccessLevel level, object scope, params object[] locals)
    {
        return Wide16BSoql.Run(soql, false, () => DynamicQuery(soql, level, scope, locals));
    }

    private static QueryRows DynamicQuery(string soql, AccessLevel level, object scope, params object[] locals)
    {
        using var sharing = SharingRuntime.Enter(soql, level);
        soql = SecurityEnforcement.Prepare(SoqlWide3.Space(soql), level);
        SoqlCompat.ValidateCustomFields(soql);
        Wide7BCompat.CheckQuery(soql);
        var binds = ResolveStrictBinds(ref soql, scope, locals);
        Wide16BSoql.CheckBinds(soql, binds, false);
        try { return RunDynamic(soql, binds, level); }
        catch (QueryException e) when (Wide16BSoql.Missing(e.Message, false) is { } text) { throw new QueryException(text); }
    }

    public static QueryRows dynamicQueryWithBinds(string soql, Map<string, object> binds, AccessLevel? level) =>
        dynamicQueryWithBinds(soql, binds, level ?? throw new NullPointerException("Attempt to de-reference a null object"));

    public static QueryRows dynamicQueryWithBinds(string soql, Map<string, object> binds, AccessLevel level)
    {
        return Wide16BSoql.Run(soql, false, () =>
        {
            SoqlCompat.ValidateCustomFields(soql);
            Wide7BCompat.CheckQuery(soql);
            Wide16BSoql.CheckBinds(soql, binds, true);
            return RunDynamic(soql, binds, level);
        });
    }

    private static QueryRows RunDynamic(string soql, Map<string, object> binds, AccessLevel level)
    {
        if (!DataCompatRuntime.IsAggregate(soql))
        {
            QueryRows found;
            try { found = Database.queryWithBinds(soql, binds, level); }
            catch (QueryException e) when (Wide7BCompat.RelationError(soql, e.Message) is { } text) { throw new QueryException(text); }
            SObject.TrackSelected(soql, found);
            return found;
        }
        using var sharing = SharingRuntime.Enter(soql, level);
        soql = SecurityEnforcement.Prepare(soql, level);
        var rows = new QueryRows();
        foreach (var aggregate in Database.aggregateQueryWithBinds(soql, binds))
        {
            var row = new SObject("AggregateResult") { CompleteAggregate = aggregate.Complete, Columns = aggregate.Columns };
            foreach (var pair in aggregate.getPopulatedFieldsAsMap()) row.put(pair.Key, pair.Value);
            rows.add(row);
        }

        return rows;
    }

    public static int dynamicCount(string soql, object scope, params object[] locals) =>
        dynamicCount(Wide13ACompat.DefaultCount(soql), AccessLevel.SYSTEM_MODE, scope, locals);

    public static int dynamicCount(string soql, AccessLevel level, object scope, params object[] locals) =>
        Wide16BSoql.Run(soql, true, () => DynamicCount(soql, level, scope, locals));

    private static int DynamicCount(string soql, AccessLevel level, object scope, params object[] locals)
    {
        using var sharing = SharingRuntime.Enter(soql, level);
        soql = SecurityEnforcement.Prepare(soql, level);
        Wide7BCompat.CheckQuery(soql);
        var binds = ResolveStrictBinds(ref soql, scope, locals);
        Wide16BSoql.CheckBinds(soql, binds, false);
        try { return Database.countQueryWithBinds(soql, binds, level); }
        catch (QueryException e) when (Wide16BSoql.Missing(e.Message, false) is { } text) { throw new QueryException(text); }
    }

    public static int dynamicCountWithBinds(string soql, Map<string, object> binds, AccessLevel? level)
    {
        return Wide16BSoql.Run(soql, true, () =>
        {
            Wide7BCompat.CheckQuery(soql);
            Wide16BSoql.CheckBinds(soql, binds, true);
            return Database.countQueryWithBinds(soql, binds, level);
        });
    }

    public static Database.QueryLocator dynamicLocator(string soql, object scope, params object[] locals) =>
        dynamicLocator(soql, AccessLevel.SYSTEM_MODE, scope, locals);

    public static Database.QueryLocator dynamicLocator(string soql, AccessLevel level, object scope, params object[] locals)
    {
        var original = soql;
        using var sharing = SharingRuntime.Enter(soql, level);
        soql = SecurityEnforcement.Prepare(soql, level);
        Wide7BCompat.CheckQuery(soql);
        var binds = ResolveBinds(ref soql, scope, locals);
        return new Database.QueryLocator(original, () => Database.queryWithBinds(soql, binds, level)).Counted();
    }

    public static Database.QueryLocator dynamicLocator(IEnumerable<SObject> rows, object scope, params object[] locals) => Database.getQueryLocator(rows);
    public static Database.QueryLocator dynamicLocator(IEnumerable<SObject> rows, AccessLevel level, object scope, params object[] locals) => Database.getQueryLocator(rows, level);

    private static Map<string, object> ResolveBinds(ref string soql, object scope, object[] locals)
    {
        var binds = new Map<string, object>();
        if (string.IsNullOrEmpty(soql) || soql.IndexOf(':') < 0) return binds;
        var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i + 1 < (locals?.Length ?? 0); i += 2) values.TryAdd((string)locals[i], locals[i + 1]);

        var sb = new StringBuilder();
        var cursor = 0;
        var n = 0;
        foreach (Match m in DataCompatRuntime.Bind.Matches(DataCompatRuntime.Mask(soql)))
        {
            var path = Regex.Replace(m.Groups[1].Value, @"\s", "").Split('.');
            if (!TryResolve(path, values, scope, out var value)) continue;
            var name = "p" + n++;
            var start = soql.IndexOf(':', m.Index);
            sb.Append(soql, cursor, start - cursor);
            if (start > 0 && char.IsLetter(soql[start - 1])) sb.Append(' ');
            sb.Append(':').Append(name);
            cursor = m.Index + m.Length;
            binds.put(name, Wide16BSoql.W23BUnboxBind(value));
        }

        soql = sb.Append(soql, cursor, soql.Length - cursor).ToString();
        return binds;
    }

    private static bool TryResolve(string[] path, Dictionary<string, object> values, object scope, out object value)
    {
        value = null;
        var next = 1;
        if (values.TryGetValue(path[0], out value)) { }
        else if (path[0].Equals("this", StringComparison.OrdinalIgnoreCase) && scope is not global::System.Type) value = scope;
        else if (!TryScopeMember(scope, path[0], out value))
        {
            var owner = scope as global::System.Type ?? scope?.GetType();
            var other = owner?.Assembly.GetTypes().FirstOrDefault(t => t.Namespace == owner.Namespace && t.Name.Equals(path[0], StringComparison.OrdinalIgnoreCase));
            if (other == null || path.Length < 2 || !TryMember(other, null, path[1], out value)) return false;
            next = 2;
        }

        for (; next < path.Length; next++)
        {
            if (value == null) throw new QueryException("Variable does not exist: " + string.Join(".", path));
            if (value is SObject record) value = record.get(path[next]);
            else if (!TryMember(value.GetType(), value, path[next], out value)) return false;
        }

        return true;
    }

    private static bool TryScopeMember(object scope, string name, out object value)
    {
        value = null;
        if (scope == null) return false;
        var type = scope as global::System.Type ?? scope.GetType();
        if (TryMember(type, scope is global::System.Type ? null : scope, name, out value)) return true;
        for (var outer = type.DeclaringType; outer != null; outer = outer.DeclaringType)
        {
            if (TryMember(outer, null, name, out value)) return true;
        }

        return false;
    }

    private static bool TryMember(global::System.Type type, object target, string name, out object value)
    {
        value = null;
        var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        if (target != null) flags |= BindingFlags.Instance;
        for (var t = type; t != null && t != typeof(object); t = t.BaseType)
        {
            foreach (var member in t.GetMembers(flags))
            {
                if (!member.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && !member.Name.Equals(name + "_kw", StringComparison.OrdinalIgnoreCase)) continue;
                if (member is FieldInfo field) { value = field.GetValue(target); return true; }
                if (member is PropertyInfo { CanRead: true } prop && prop.GetIndexParameters().Length == 0) { value = prop.GetValue(target); return true; }
            }
        }

        return false;
    }
}
