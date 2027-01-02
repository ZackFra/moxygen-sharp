using System.Text;
using System.Text.RegularExpressions;
using Apex.System;
using AccessLevel = Apex.System.System.AccessLevel;
using Rows = Apex.System.List<Apex.System.SObject>;
using Results = Apex.System.List<Apex.System.List<Apex.System.SObject>>;

namespace Apex.ApexSharp;

// Evaluates SOSL RETURNING clauses (WHERE, ORDER BY, LIMIT, OFFSET) and the
// overall LIMIT through the SOQL engine.
public static partial class Sosl
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private static readonly Regex Head = new(@"^\s*FIND\s*(?:'(?<q>(?:\\.|[^'\\])*)'|\{(?<b>(?:\\.|[^}\\])*)\}|:\s*(?<v>[A-Za-z_][\w.]*))", I);
    private static readonly Regex Scope = new(@"\bIN\s+(ALL|NAME|EMAIL|PHONE|SIDEBAR)\s+FIELDS\b", I);
    private static readonly Regex ReturningAt = new(@"\bRETURNING\b", I);
    private static readonly Regex OverallLimit = new(@"\bLIMIT\s+(\d+|:\s*[\w.]+)\s*$", I);
    private static readonly Regex Spec = new(@"^\s*(?<obj>[A-Za-z_]\w*)\s*(?:\((?<body>.*)\))?\s*$", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Mode = new(@"\bWITH\s+(USER_MODE|SYSTEM_MODE)\b", I);

    internal static Map<string, object> ResolveDynamic(ref string sosl, Func<string, (string, Map<string, object>)> resolve)
    {
        var head = Head.Match(sosl ?? "");
        var (rest, binds) = resolve((sosl ?? "").Substring(head.Length));
        if (sosl != null) sosl = head.Value + rest;
        return binds;
    }

    public static Results find(string sosl, params object[] parameters) => Execute(sosl, parameters, null, AccessLevel.SYSTEM_MODE, null);

    internal static Results Execute(string sosl, object[] parameters, Map<string, object> named, AccessLevel level, Apex.System.List<string> objects)
    {
        Limits.recordSosl();
        var results = new Results();
        sosl ??= "";
        var head = Head.Match(sosl);
        var term = head.Groups["q"].Success ? head.Groups["q"].Value : head.Groups["b"].Value;
        var next = 0;
        if (head.Groups["v"].Success)
        {
            object bound = null;
            if (named != null) SoqlCompat.TryBind(named, head.Groups["v"].Value, out bound);
            else if (parameters != null && parameters.Length > 0) bound = parameters[next++];
            term = Convert.ToString(bound);
        }

        var rest = sosl.Substring(head.Length);
        var mode = Mode.Match(DataCompatRuntime.Mask(rest));
        if (mode.Success)
        {
            if (SoqlCompat.Same(mode.Groups[1].Value, "USER_MODE")) level = AccessLevel.USER_MODE;
            rest = rest.Remove(mode.Index, mode.Length);
        }

        var binds = named ?? new Map<string, object>();
        if (named == null && parameters != null)
        {
            var edits = new Apex.System.List<(int, int, string)>();
            foreach (Match m in Regex.Matches(DataCompatRuntime.Mask(rest), @"(?<!\d):\s*([A-Za-z_][\w.]*)"))
            {
                if (next >= parameters.Length) break;
                var name = "p" + next;
                binds[name] = parameters[next++];
                edits.Add((m.Index, m.Length, ":" + name));
            }
            rest = SoqlCompat.Apply(rest, edits);
        }

        var at = ReturningAt.Match(DataCompatRuntime.Mask(rest));
        if (!at.Success) return results;
        var scope = Scope.Match(rest.Substring(0, at.Index)).Groups[1].Value.ToUpperInvariant();
        if (scope is "" or "SIDEBAR") scope = "ALL";
        var returning = rest.Substring(at.Index + at.Length).Trim();

        var masked = DataCompatRuntime.Mask(returning);
        var with = Regex.Match(SoqlCompat.Flat(masked), @"\b(WITH|UPDATE)\s+\w", RegexOptions.IgnoreCase);
        int? total = null;
        var overall = OverallLimit.Match(SoqlCompat.Flat(masked));
        if (overall.Success)
        {
            total = SoqlCompat.Count(overall.Groups[1].Value, binds);
            returning = returning.Substring(0, overall.Index).Trim();
        }
        if (with.Success && with.Index < returning.Length) returning = returning.Substring(0, with.Index).Trim();

        var caps = new Apex.System.List<int>();
        var specs = SoqlCompat.Split(returning);
        CheckSpecs(specs, named != null || head.Groups["b"].Success);
        Distinct(specs);
        foreach (var clause in specs)
        {
            var spec = Spec.Match(clause);
            if (!spec.Success) continue;
            var target = spec.Groups["obj"].Value;
            objects?.Add(target);
            var rows = Limits.Unmetered(() => W23BSearchTracked(target, spec.Groups["body"].Value.Trim(), term, scope, binds, level, named != null || head.Groups["b"].Success));
            if (total != null) caps.Add(Cap(spec.Groups["body"].Value, binds));
            results.Add(rows);
        }
        if (total != null) Share(results, caps, total.Value);
        return results;
    }

    private static Rows SearchObject(string target, string body, string term, string scope, Map<string, object> binds, AccessLevel level, bool dynamic = false)
    {
        var clauses = SoqlCompat.Clauses(body, SoqlCompat.Flat(DataCompatRuntime.Mask(body)), 0, out var first);
        var fields = ListView.Replace(body.Substring(0, first), "").Trim();
        string Get(string name) => clauses.FirstOrDefault(c => c.Name == name).Body;
        W23BCheckSearch(target, fields, Get("WHERE"), Get("ORDER BY"), dynamic);
        var fixedIds = Test.FixedIds;
        var shaped = clauses.Count > 0;

        if (fixedIds != null && !shaped)
        {
            if (level == AccessLevel.USER_MODE) SecurityEnforcement.Prepare($"SELECT {(fields.Length == 0 ? "Id" : fields)} FROM {target}", level);
            var kept = new Rows();
            foreach (var id in fixedIds)
            {
                var row = LocalDatabase.GetById(id);
                if (row != null && SoqlCompat.Same(row.ApiName, target) && !CorpusApiRuntime.IsDeleted(row.Id) && SharingRuntime.Visible(row, level)) kept.Add(row);
            }
            return ProjectFixed(target, fields, kept);
        }

        if (fields.Length == 0) fields = fixedIds != null ? "Id" : "Id, Name";
        var local = new Map<string, object>(binds);
        var conditions = new Apex.System.List<string>();
        if (Get("WHERE") is { } where) conditions.Add("(" + where + ")");
        var limit = Get("LIMIT");
        var offset = Get("OFFSET");
        var order = Get("ORDER BY");

        if (fixedIds != null)
        {
            local["mxfixed"] = new Apex.System.List<object>(fixedIds.Cast<object>());
            conditions.Add("Id IN :mxfixed");
        }
        else if (shaped)
        {
            // Match on the full rows first so ORDER BY, LIMIT, and OFFSET apply to hits only.
            var candidates = Database.query($"SELECT {fields} FROM {target}");
            var hits = new Apex.System.List<object>();
            foreach (var row in candidates)
            {
                if (Matches(row, term, scope) || Matches(SoqlCompat.Stored(row.Id), term, scope)) hits.Add(row.Id);
            }
            local["mxfixed"] = hits;
            conditions.Add("Id IN :mxfixed");
        }

        var soql = new StringBuilder($"SELECT {fields} FROM {target}");
        if (conditions.Count > 0) soql.Append(" WHERE ").Append(string.Join(" AND ", conditions));
        if (order != null) soql.Append(" ORDER BY ").Append(order);
        // Fixed results keep their given order, so paging waits until they are sorted.
        var paged = fixedIds != null && order == null && (limit != null || offset != null)
            && int.TryParse(limit?.Trim() ?? "2147483647", out _) && int.TryParse(offset?.Trim() ?? "0", out _);
        if (limit != null && !paged) soql.Append(" LIMIT ").Append(limit);
        if (offset != null && !paged) soql.Append(" OFFSET ").Append(offset);
        var found = W23BSearchRows(soql.ToString(), local, level, dynamic);
        if (!shaped) return new Rows(found.Where(row => Matches(row, term, scope)));
        if (fixedIds != null && order == null)
        {
            var rank = fixedIds.Select(id => id?.to15()).ToList();
            var ranked = found.OrderBy(row => rank.IndexOf(row.Id?.to15())).AsEnumerable();
            if (paged) ranked = ranked.Skip(int.Parse(offset?.Trim() ?? "0")).Take(int.Parse(limit?.Trim() ?? "2147483647"));
            return new Rows(ranked);
        }
        return new Rows(found);
    }
}

public static partial class Search
{
    public static Results query(string sosl, AccessLevel accessLevel) => Sosl.Execute(Sosl.Checked(sosl), null, null, accessLevel, null);

    public static SearchResults find(string sosl) => find(sosl, AccessLevel.SYSTEM_MODE);

    public static SearchResults find(string sosl, AccessLevel accessLevel)
    {
        var objects = new Apex.System.List<string>();
        var rows = Sosl.Execute(Sosl.Checked(sosl), null, null, accessLevel, objects);
        return new SearchResults(objects, rows);
    }

    public partial class SearchResults
    {
        private readonly Dictionary<string, Apex.System.List<SearchResult>> byType = new(StringComparer.OrdinalIgnoreCase);

        internal SearchResults(Apex.System.List<string> objects, Results rows)
        {
            for (var i = 0; i < objects.Count; i++) byType[objects[i]] = new Apex.System.List<SearchResult>(rows[i].Select(r => new SearchResult(r)));
        }

        public Apex.System.List<SearchResult> get(string sObjectType) =>
            sObjectType != null && byType.TryGetValue(sObjectType, out var found) ? found : sObjectType == null || byType.Count == 0 ? new Apex.System.List<SearchResult>() : throw new NoDataFoundException($"You are trying to retrieve a SObject type that was not part of the search query [{sObjectType}]");
    }

    public partial class SearchResult
    {
        private readonly SObject record;
        internal SearchResult(SObject record) { this.record = record; }
        public SObject getSObject() => record;
        public Snippet getSnippet() => null;
        public Snippet getSnippet(string field) => null;
    }

    public class Snippet
    {
        public string getText() => null;
        public string getWholeFields() => null;
    }
}

public static partial class Soql
{
    public static Results dynamicSearch(string sosl, object scope, params object[] locals) => dynamicSearch(sosl, AccessLevel.SYSTEM_MODE, scope, locals);

    public static Results dynamicSearch(string sosl, AccessLevel level, object scope, params object[] locals)
    {
        var binds = Sosl.ResolveDynamic(ref sosl, (s) => { var b = ResolveBinds(ref s, scope, locals); return (s, b); });
        return Sosl.Execute(Sosl.Checked(sosl), null, binds, level, null);
    }

    public static Search.SearchResults dynamicFind(string sosl, object scope, params object[] locals) => dynamicFind(sosl, AccessLevel.SYSTEM_MODE, scope, locals);

    public static Search.SearchResults dynamicFind(string sosl, AccessLevel level, object scope, params object[] locals)
    {
        var binds = Sosl.ResolveDynamic(ref sosl, (s) => { var b = ResolveBinds(ref s, scope, locals); return (s, b); });
        var objects = new Apex.System.List<string>();
        var rows = Sosl.Execute(Sosl.Checked(sosl), null, binds, level, objects);
        return new Search.SearchResults(objects, rows);
    }
}
