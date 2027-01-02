using System.Globalization;
using System.Text.RegularExpressions;
using Day = System.DateTime;

namespace Apex.System;

public static partial class SoqlCompat
{
    private const string Literal = @"(?:YESTERDAY|TODAY|TOMORROW|(?:LAST|NEXT)_90_DAYS|(?:LAST|THIS|NEXT)_(?:FISCAL_)?(?:WEEK|MONTH|QUARTER|YEAR)|(?:LAST|NEXT)_N_(?:DAYS|(?:FISCAL_)?(?:WEEKS|MONTHS|QUARTERS|YEARS))\s*:\s*\d{1,5}|N_(?:DAYS|(?:FISCAL_)?(?:WEEKS|MONTHS|QUARTERS|YEARS))_AGO\s*:\s*\d{1,5})";
    private const string Quoted = @"'(?:\\.|[^'\\])*'";
    private static readonly Regex Birthday = new(@"(?<![\w.:])(?<f>(?:[A-Za-z_]\w*\.)?Birthdate)\s*(?<op><=|>=|!=|<>|=|<|>)\s*(?<v>" + Literal + @")\b", I);
    private static readonly Regex WeekFilter = new(@"(?<![\w.])(?<fn>WEEK_IN_(?:YEAR|MONTH))\s*\(\s*(?<f>[A-Za-z_][\w.]*)\s*\)\s*(?<op><=|>=|!=|<>|=|<|>)\s*(?:(?<v>-?\d{1,6})\b|:\s*(?<bind>\w+)\b)", I);
    private static readonly Regex PolyFilter = new(@"(?<![\w.:])(?<rel>What|Who|Parent)\.(?<f>Name|Type|FirstName|LastName)\s*(?:(?<op>!=|<>|=|\bLIKE\b)\s*(?<v>" + Quoted + @"|null\b|:\s*\w+)|(?<not>\bNOT\s+)?\bIN\s*(?:\(\s*(?<list>" + Quoted + @"(?:\s*,\s*" + Quoted + @")*)\s*\)|:\s*(?<bind>\w+)\b))", I);
    private static readonly Regex GroupedLabel = new(@"(?<![\w.])toLabel\s*\(\s*[\w.]+\s*\)\s*(?!from\b|as\b)[A-Za-z_]\w*\s*(?:,|from\b)", I);

    internal static bool KeepsGroupedLabels(string soql)
    {
        if (!GroupedLabel.IsMatch(soql)) return false;
        var shape = Parse(soql);
        return shape != null && shape.Alias == null && shape.Has("GROUP BY") && FieldsOf(shape.From) != null && Fetch != null
            && shape.Clauses.All(c => c.Name is "USING SCOPE" or "WHERE" or "GROUP BY" or "HAVING" or "ORDER BY" or "LIMIT" or "OFFSET")
            && !shape.Clauses.Any(c => c.Body.Contains("tolabel", StringComparison.OrdinalIgnoreCase))
            && Split(shape.Select).All(i => !i.Contains("tolabel", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(i, @"^tolabel\s*\(\s*[\w.]+\s*\)\s*[A-Za-z_]\w*$", RegexOptions.IgnoreCase) && Field(shape.From, Regex.Match(i, @"\(\s*([\w.]+)").Groups[1].Value) != null);
    }

    internal static string PrepareWide12B(string soql, Map<string, object> binds)
    {
        if (binds == null || LocalDatabase.AllHandler == null || soql.IndexOf("where", StringComparison.OrdinalIgnoreCase) < 0) return soql;
        var masked = DataCompatRuntime.Mask(soql);
        if (!Birthday.IsMatch(masked) && !WeekFilter.IsMatch(masked) && !PolyFilter.IsMatch(soql)) return soql;
        return ResolveFilters(soql, null, false, binds);
    }

    private static string ResolveFilters(string soql, string parent, bool child, Map<string, object> binds)
    {
        var shape = Parse(soql);
        if (shape == null || shape.Alias != null) return soql;
        var target = child ? (parent == null ? null : Child(parent, shape.From)?.getChildSObject().ToString()) : shape.From;
        if (target == null || FieldsOf(target) == null) return soql;
        var masked = DataCompatRuntime.Mask(soql);
        var inner = Subqueries(masked);
        var edits = new List<(int, int, string)>();
        foreach (var (start, end) in inner)
        {
            var body = soql.Substring(start + 1, end - start - 1);
            var rewritten = ResolveFilters(body, target, end <= shape.FromEnd, binds);
            if (rewritten != body) edits.Add((start + 1, end - start - 1, rewritten));
        }

        if (shape.Get("WHERE") is { } where)
        {
            var at = Regex.Match(Flat(masked).Substring(shape.FromEnd), @"\bWHERE\s*", RegexOptions.IgnoreCase);
            var from = shape.FromEnd + at.Index + at.Length;
            var to = from + where.Length;
            bool Mine(Match m) => m.Index + m.Length <= to && !inner.Any(s => m.Index > s.Start && m.Index < s.End);
            void Put(Match m, Func<SObject, bool> test)
            {
                if (test == null) return;
                var ids = new List<ID>();
                foreach (var row in LocalDatabase.AllHandler(target).ToArray())
                    if (row?.Id != null && (DataCompatRuntime.IncludeDeleted || !CorpusApiRuntime.IsDeleted(row.Id)) && test(row)) ids.Add(row.Id);
                if (ids.Count == 0) { edits.Add((m.Index, m.Length, "Id = null")); return; }
                var n = binds.Count;
                while (binds.ContainsKey("mxrows" + n)) n++;
                binds["mxrows" + n] = ids;
                edits.Add((m.Index, m.Length, "Id IN :mxrows" + n));
            }

            foreach (Match m in Birthday.Matches(masked, from))
            {
                if (!Mine(m)) continue;
                var path = m.Groups["f"].Value;
                var owner = path.Contains('.') ? Relationship(target, path.Substring(0, path.IndexOf('.')))?.getReferenceTo() : null;
                if (!Same(path.Contains('.') ? (owner?.Count == 1 ? owner[0].ToString() : null) : target, "Contact")) continue;
                var test = Wide12BSoql.Birthday(m.Groups["op"].Value, Regex.Replace(m.Groups["v"].Value, @"\s", "").ToUpperInvariant(), out var all);
                if (all) edits.Add((m.Index, m.Length, "Id != null"));
                else if (test != null) Put(m, row => test((Read(row, path) as Date)?.toDateTime()));
            }
            foreach (Match m in WeekFilter.Matches(masked, from))
            {
                if (!Mine(m) || DateFunction == null) continue;
                var path = m.Groups["f"].Value;
                var field = Describe(target, path, out var poly);
                if (field == null || poly || field.getType() is not (DisplayType.DATE or DisplayType.DATETIME)) continue;
                decimal wanted;
                if (m.Groups["v"].Success) wanted = decimal.Parse(m.Groups["v"].Value, CultureInfo.InvariantCulture);
                else if (TryBind(binds, m.Groups["bind"].Value, out var bound) && IsNumber(ApexBoxing.Unbox(bound))) wanted = Number(ApexBoxing.Unbox(bound));
                else continue;
                var op = m.Groups["op"].Value;
                var fn = m.Groups["fn"].Value.ToLowerInvariant();
                Put(m, row =>
                {
                    var value = Read(row, path);
                    var week = value == null ? null : Wide11BSoql.DateFunction(fn, value);
                    if (week == null || !IsNumber(week)) return op is "!=" or "<>";
                    var c = Number(week).CompareTo(wanted);
                    return op switch { "=" => c == 0, "<" => c < 0, ">" => c > 0, "<=" => c <= 0, ">=" => c >= 0, _ => c != 0 };
                });
            }
            foreach (Match m in PolyFilter.Matches(soql, from))
            {
                if (!Mine(m) || masked[m.Index] != soql[m.Index]) continue;
                var rel = m.Groups["rel"].Value;
                var link = Wide12BSoql.PolyLink(target, rel);
                if (link == null) continue;
                var name = m.Groups["f"].Value;
                var test = PolyTest(m, binds);
                if (test != null) Put(m, row => test(Convert.ToString(Wide12BSoql.NameValue(Stored(row.GetStoredField(link)), name), CultureInfo.InvariantCulture)));
            }
        }
        return Apply(soql, edits);
    }

    private static string Unquote(string s) => Regex.Replace(s.Substring(1, s.Length - 2), @"\\(.)", "$1");

    private static Func<string, bool> PolyTest(Match m, Map<string, object> binds)
    {
        static bool Eq(string a, string b) => string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);
        if (m.Groups["op"].Success)
        {
            var op = m.Groups["op"].Value.ToUpperInvariant();
            var raw = m.Groups["v"].Value;
            string value = null;
            if (raw[0] == '\'') value = Unquote(raw);
            else if (raw[0] == ':')
            {
                if (!TryBind(binds, raw.Substring(1).Trim(), out var bound) || bound is not (null or string)) return null;
                value = (string)bound;
            }
            if (op == "LIKE") return value == null ? null : v => !string.IsNullOrEmpty(v) && Like(v, value);
            return op == "=" ? v => Eq(v, value) : v => !Eq(v, value);
        }
        List<string> items;
        if (m.Groups["list"].Success) items = new List<string>(Regex.Matches(m.Groups["list"].Value, Quoted).Select(q => Unquote(q.Value)));
        else if (TryBind(binds, m.Groups["bind"].Value, out var bound) && bound is global::System.Collections.IEnumerable many && bound is not string)
        {
            var all = many.Cast<object>().ToArray();
            if (all.Any(v => v is not (null or string))) return null;
            items = new List<string>(all.Cast<string>());
        }
        else return null;
        var negate = m.Groups["not"].Success;
        return v => items.Any(i => Eq(v, i)) != negate;
    }
}

public static class Wide12BSoql
{
    private static (Day Start, Day End)? LiteralRange(string literal)
    {
        var today = Date.today().toDateTime();
        switch (literal)
        {
            case "TODAY": return (today, today);
            case "YESTERDAY": return (today.AddDays(-1), today.AddDays(-1));
            case "TOMORROW": return (today.AddDays(1), today.AddDays(1));
            case "LAST_90_DAYS": return (today.AddDays(-90), today);
            case "NEXT_90_DAYS": return (today.AddDays(1), today.AddDays(90));
        }
        var parts = literal.Split(':');
        var n = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 1;
        var words = parts[0].Replace("FISCAL_", "").Split('_');
        var unit = words[^1] == "AGO" ? words[1] : words[^1];
        unit = unit.TrimEnd('S');
        if (unit == "DAY")
            return words[0] switch { "LAST" => (today.AddDays(-n), today), "NEXT" => (today.AddDays(1), today.AddDays(n)), _ => (today.AddDays(-n), today.AddDays(-n)) };
        var months = unit == "MONTH" ? 1 : 3;
        var origin = unit == "WEEK" ? today.AddDays(-(int)today.DayOfWeek) : new Day(today.Year, (today.Month - 1) / months * months + 1, 1);
        Day At(int k) => unit == "WEEK" ? origin.AddDays(7 * k) : origin.AddMonths(months * k);
        var (from, to) = words[0] switch { "THIS" => (0, 1), "LAST" => (-n, 0), "NEXT" => (1, n + 1), _ => (-n, 1 - n) };
        return (At(from), At(to).AddDays(-1));
    }

    private static int Key(Day d) => d.Month * 100 + d.Day;

    // Date literals on Birthdate compare only the month and day.
    internal static Func<Day?, bool> Birthday(string op, string literal, out bool all)
    {
        all = false;
        if (literal.Contains("YEAR") || literal == "NEXT_N_DAYS:0") { all = true; return null; }
        if (LiteralRange(literal) is not { } range) return null;
        if (range.End < range.Start) { all = true; return null; }
        int s = Key(range.Start), e = Key(range.End);
        var wrapped = s > e;
        Func<int, bool> inside = wrapped ? x => x >= s || x <= e : x => x >= s && x <= e;
        Func<int, bool> gap = x => x < s && x > e;
        Func<int, bool> test = op switch
        {
            "=" => inside,
            "<" => wrapped ? gap : x => x < s,
            "<=" => wrapped ? _ => true : x => x <= e,
            ">" => wrapped ? gap : x => x > e,
            ">=" => wrapped ? _ => true : x => x >= s,
            _ => x => !inside(x)
        };
        var nulls = op is "!=" or "<>" || wrapped && op is "<=" or ">=" || !wrapped && op == ">=" && s == 101;
        return d => d == null ? nulls : test(Key(d.Value));
    }

    internal static string PolyLink(string target, string rel)
    {
        var activity = SoqlCompat.Same(target, "Task") || SoqlCompat.Same(target, "Event");
        var attached = SoqlCompat.Same(target, "Note") || SoqlCompat.Same(target, "Attachment");
        if (activity && SoqlCompat.Same(rel, "What")) return "WhatId";
        if (activity && SoqlCompat.Same(rel, "Who")) return "WhoId";
        return attached && SoqlCompat.Same(rel, "Parent") ? "ParentId" : null;
    }

    private static readonly string[] NameFields = ("Id Name Type Alias Email FirstName IsActive LastName LastReferencedDate LastViewedDate MiddleName Phone RecordTypeId Title Username UserRoleId ProfileId").Split(' ');

    internal static string NameField(string field) =>
        NameFields.FirstOrDefault(f => SoqlCompat.Same(f, field)) ?? SoqlCompat.Field("Name", field)?.getName();

    internal static object NameValue(SObject record, string field)
    {
        if (record == null) return null;
        if (SoqlCompat.Same(field, "Type")) return record.ApiName;
        if (SoqlCompat.Same(field, "Id")) return record.Id;
        var known = SoqlCompat.Field(record.ApiName, field);
        return known == null ? null : record.Peek(known.getName());
    }

    private static readonly Regex TypeOf = new(@"\bTYPEOF\s+(?<rel>\w+)\s+(?<body>.*?)\s*\bEND\b", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Branch = new(@"\G\s*(?:WHEN\s+(?<type>\w+)\s+THEN|(?<else>ELSE))\s+(?<fields>[A-Za-z_][\w.]*(?:\s*,\s*[A-Za-z_][\w.]*)*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private sealed class Clause
    {
        public DescribeFieldResult Link;
        public readonly Dictionary<string, string[]> When = new(StringComparer.OrdinalIgnoreCase);
        public string[] Else;
    }

    internal static Func<string, Map<string, object>, List<SObject>> Wrap(Func<string, Map<string, object>, List<SObject>> run) => (q, b) => Query(run, q, b);

    private static List<SObject> Query(Func<string, Map<string, object>, List<SObject>> run, string soql, Map<string, object> binds)
    {
        if (soql == null || soql.IndexOf("typeof", StringComparison.OrdinalIgnoreCase) < 0 || SoqlCompat.Fetch == null) return run(soql, binds);
        List<SObject> Fallback() => Wide11BSoql.Wrap(run)(soql, binds);
        var shape = SoqlCompat.Parse(soql);
        if (shape == null || shape.Alias != null || shape.Has("GROUP BY") || SoqlCompat.FieldsOf(shape.From) == null || DataCompatRuntime.IsAggregate(soql)) return Fallback();
        var matches = TypeOf.Matches(SoqlCompat.Flat(DataCompatRuntime.Mask(shape.Select))).Cast<Match>().ToArray();
        if (matches.Length == 0) return Fallback();

        var clauses = new List<Clause>();
        foreach (var m in matches)
        {
            var clause = new Clause { Link = SoqlCompat.Relationship(shape.From, m.Groups["rel"].Value) };
            if (clause.Link == null || clause.Link.getReferenceTo().Count < 2) return Fallback();
            var body = m.Groups["body"].Value.Trim();
            var at = 0;
            for (var b = Branch.Match(body); b.Success; b = b.NextMatch())
            {
                var fields = b.Groups["fields"].Value.Split(',').Select(f => f.Trim()).ToArray();
                at = b.Index + b.Length;
                if (b.Groups["else"].Success)
                {
                    if (fields.Any(f => NameField(f) == null)) return Fallback();
                    clause.Else = fields.Select(NameField).ToArray();
                    break;
                }
                var type = b.Groups["type"].Value;
                if (SoqlCompat.FieldsOf(type) == null || fields.Any(f => SoqlCompat.Describe(type, f, out _) == null)) return Fallback();
                clause.When[type] = fields;
            }
            if (at == 0 || at != body.Length) return Fallback();
            clauses.Add(clause);
        }

        var rest = SoqlCompat.Apply(shape.Select, new List<(int, int, string)>(matches.Select(m => (m.Index, m.Length, ""))));
        var plain = new List<string>(SoqlCompat.Split(rest).Where(s => s.Length > 0));
        var rows = run("SELECT " + (plain.Count == 0 ? "Id" : string.Join(", ", plain)) + " FROM " + shape.From + soql.Substring(shape.FromEnd), binds);
        if (rows == null || rows.Count == 0) return rows;

        foreach (var clause in clauses)
        {
            var link = clause.Link.getName();
            var rel = clause.Link.getRelationshipName();
            var parents = new Dictionary<string, SObject>();
            var wanted = new Dictionary<string, List<ID>>();
            foreach (var row in rows)
            {
                var parent = row?.Id == null ? null : Parent(SoqlCompat.Stored(row.Id)?.GetStoredField(link), clause.Link);
                if (parent != null && clause.When.ContainsKey(parent.ApiName))
                    (wanted.TryGetValue(parent.ApiName, out var ids) ? ids : wanted[parent.ApiName] = new List<ID>()).Add(parent.Id);
            }
            foreach (var (type, ids) in wanted)
            {
                var fields = clause.When[type];
                if (fields.Any(f => f.Contains('.'))) SoqlCompat.Seed?.Invoke("User");
                var select = string.Join(", ", fields.Prepend("Id").Distinct(StringComparer.OrdinalIgnoreCase));
                foreach (var found in SoqlCompat.Fetch($"SELECT {select} FROM {type} WHERE Id IN :mxtypeof", new Map<string, object> { ["mxtypeof"] = ids }) ?? new List<SObject>())
                {
                    foreach (var f in fields) if (!f.Contains('.') && !found.isSet(f)) found.PutInternal(SoqlCompat.Field(type, f).getName(), null);
                    found.HideNullFields = true;
                    parents[found.Id.to15()] = found;
                }
            }
            var chosen = clause.Else == null ? null : new HashSet<string>(clause.Else.Append("Id"), StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows)
            {
                if (row?.Id == null) continue;
                var id = DataCompatRuntime.AsId(SoqlCompat.Stored(row.Id)?.GetStoredField(link));
                if (id == null) continue;
                row.PutInternal(link, id);
                var parent = Parent(id, clause.Link);
                SObject shown = null;
                if (parent != null && clause.When.ContainsKey(parent.ApiName)) parents.TryGetValue(id.to15(), out shown);
                else if (parent != null && clause.Else != null)
                {
                    shown = new Apex.SObjects.Name { HideNullFields = true, NamedType = parent.ApiName };
                    shown.PutInternal("Id", id);
                    foreach (var f in clause.Else) shown.PutInternal(f, NameValue(parent, f));
                    shown.TrackName(chosen);
                }
                row.AdoptParent(rel, shown);
            }
        }
        return rows;
    }

    private static SObject Parent(object id, DescribeFieldResult link)
    {
        var parent = SoqlCompat.Stored(id);
        if (parent == null && id != null && SoqlCompat.Seed != null && link.getReferenceTo().Any(r => r.ToString() == "User"))
        {
            SoqlCompat.Seed("User");
            parent = SoqlCompat.Stored(id);
        }
        return parent;
    }
}
