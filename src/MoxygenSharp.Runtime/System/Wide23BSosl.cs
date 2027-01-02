using System.Text.RegularExpressions;
using Apex.System;
using AccessLevel = Apex.System.System.AccessLevel;
using Rows = Apex.System.List<Apex.System.SObject>;

namespace Apex.ApexSharp;

// Rows found by SOSL follow the rules of rows read by SOQL.
public static partial class Sosl
{
    private static readonly Regex W23BWrappedFields = new(@"^\s*(?:[A-Za-z_][\w.]*|(?:toLabel|format)\s*\(\s*[A-Za-z_][\w.]*\s*\))(?:\s*,\s*(?:[A-Za-z_][\w.]*|(?:toLabel|format)\s*\(\s*[A-Za-z_][\w.]*\s*\)))*\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex W23BUnknownType = new(@"^(sObject type ')(\w+)(' is not supported)", RegexOptions.Compiled);

    private static void W23BCheckSearchBody(string body)
    {
        var flat = SoqlCompat.Flat(body);
        SoqlCompat.Clauses(body, flat, 0, out var first);
        foreach (var item in SoqlCompat.Split(body.Substring(0, first)))
            if (item.StartsWith('(')) throw new QueryException("unexpected token: '('");
        if (Regex.IsMatch(flat, @"(?<![\w.])WHERE\s*$", RegexOptions.IgnoreCase)) throw new QueryException("unexpected token: ')'");
    }

    private static void W23BCheckSearch(string target, string fields, string where, string order, bool dynamic)
    {
        if (!dynamic) return;
        var soql = $"SELECT {(fields.Length == 0 ? "Id" : fields)} FROM {target}" + (where != null ? " WHERE " + where : "") + (order != null ? " ORDER BY " + order : "");
        try
        {
            Wide16BSoql.Run(soql, false, () =>
            {
                CheckReturning(target, fields, dynamic);
                if (where != null || order != null) Wide7BCompat.CheckQuery(soql);
                return 0;
            });
        }
        catch (QueryException e) when (W23BUnknownType.Match(e.Message) is { Success: true } m && m.Groups[2].Value != m.Groups[2].Value.ToLowerInvariant())
        {
            throw new QueryException(m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant() + e.Message.Substring(m.Groups[3].Index));
        }
    }

    private static Rows W23BSearchRows(string soql, Map<string, object> binds, AccessLevel level, bool dynamic) =>
        dynamic ? Wide16BSoql.Run(soql, false, () => Database.queryWithBinds(soql, binds, level)) : Database.queryWithBinds(soql, binds, level);

    private static Rows W23BTracked(string target, string fields, Rows rows)
    {
        if (rows.Count == 0 || LocalDatabase.QueryHandler == null || !SchemaCatalog.Contains(target)) return rows;
        SObject.TrackSelected($"SELECT {(fields.Length == 0 ? "Id" : fields)} FROM {target}", rows);
        return rows;
    }

    private static Rows W23BSearchTracked(string target, string body, string term, string scope, Map<string, object> binds, AccessLevel level, bool dynamic)
    {
        var rows = SearchObject(target, body, term, scope, binds, level, dynamic);
        if (rows.Count == 0 || Test.FixedSearchResults == null) return rows;
        SoqlCompat.Clauses(body, SoqlCompat.Flat(DataCompatRuntime.Mask(body)), 0, out var first);
        return W23BTracked(target, ListView.Replace(body.Substring(0, first), "").Trim(), rows);
    }

    private static bool W23BProjectable(string fields) => PlainFields.IsMatch(fields) || W23BWrappedFields.IsMatch(fields);
}

public static partial class Search
{
    public partial class SearchResult
    {
        public override bool Equals(object obj) => obj is SearchResult other && Equals(record, other.record);
        public override int GetHashCode() => record?.GetHashCode() ?? 0;
    }
}
