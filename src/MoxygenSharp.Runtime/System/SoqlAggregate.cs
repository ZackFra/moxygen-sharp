using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Apex.System;

public partial class AggregateResult
{
    internal object Find(string field)
    {
        if (field == null) return null;
        if (values.TryGetValue(field, out var value)) return value;
        foreach (var pair in values) if (SoqlCompat.Same(pair.Key, field)) return pair.Value;
        return null;
    }
}

// Evaluates aggregate SOQL, including ROLLUP, CUBE, and GROUPING(), over the
// rows the Moxygen engine returns for the query's WHERE clause.
public static partial class SoqlAggregate
{
    private static readonly HashSet<string> Aggregates = new() { "count", "count_distinct", "sum", "avg", "min", "max", "grouping" };
    private static readonly HashSet<string> DateFunctions = new()
    {
        "calendar_month", "calendar_year", "calendar_quarter", "day_in_month", "day_in_week", "day_in_year", "day_only",
        "fiscal_month", "fiscal_quarter", "fiscal_year", "hour_in_day", "week_in_month", "week_in_year"
    };
    private static readonly Regex ExprPattern = new(@"^\s*(?:(?<fn>\w+)\s*\((?<arg>.*)\)|(?<path>[A-Za-z_][\w.]*))\s*(?<alias>[A-Za-z_]\w*)?\s*$", RegexOptions.Singleline);
    private static readonly Regex OrderPattern = new(@"^(?<expr>.+?)(?:\s+(?<dir>ASC|DESC))?(?:\s+NULLS\s+(?<nulls>FIRST|LAST))?$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
    private static readonly Regex GroupSet = new(@"^(ROLLUP|CUBE)\s*\((.*)\)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private sealed class Unsupported : global::System.Exception { }

    private sealed partial class Expr
    {
        public string Fn, Path, Alias, Name;
        public Expr Arg;
        public bool Formatted;
        public DescribeFieldResult Field;
        public string Key => Fn == null ? Path.ToLowerInvariant() : Fn + "(" + Arg?.Key + ")";
        public bool IsAggregate => Fn != null && Aggregates.Contains(Fn);
    }

    private sealed class Group
    {
        public object[] Keys;
        public bool[] Rolled;
        public readonly List<SObject> Rows = new();
    }

    private sealed class Plan
    {
        public string Target;
        public Map<string, object> Binds;
        public readonly List<Expr> Selected = new();
        public readonly List<Expr> Keys = new();
        public readonly List<string> Paths = new();
        public string Mode;
    }

    // Returns null when the query uses syntax left to the Moxygen engine.
    public static List<AggregateResult> Run(string soql, Map<string, object> binds)
    {
        var shape = SoqlCompat.Parse(soql);
        if (shape == null || shape.Alias != null || SoqlCompat.FieldsOf(shape.From) == null || SoqlCompat.Fetch == null) return null;
        if (shape.Clauses.Any(c => c.Name is not ("USING SCOPE" or "WHERE" or "GROUP BY" or "HAVING" or "ORDER BY" or "LIMIT" or "OFFSET"))) return null;
        var plan = new Plan { Target = shape.From, Binds = binds };
        try { return Evaluate(plan, shape); }
        catch (Unsupported) when (plan.Mode == null) { return null; }
        catch (Unsupported) { throw new QueryException("Unsupported GROUP BY " + plan.Mode + " query: " + soql); }
    }

    private static Expr ParseExpr(Plan plan, string text, bool allowAlias)
    {
        var m = ExprPattern.Match(text);
        if (!m.Success || (!allowAlias && m.Groups["alias"].Success)) throw new Unsupported();
        var e = new Expr { Alias = m.Groups["alias"].Success ? m.Groups["alias"].Value : null };
        if (m.Groups["path"].Success)
        {
            e.Path = m.Groups["path"].Value;
            e.Field = SoqlCompat.Describe(plan.Target, e.Path, out _);
            if (e.Field == null) throw new Unsupported();
            e.Name = e.Field.getName();
            if (!plan.Paths.Contains(e.Path, StringComparer.OrdinalIgnoreCase)) plan.Paths.Add(e.Path);
            return e;
        }
        e.Fn = m.Groups["fn"].Value.ToLowerInvariant();
        var arg = m.Groups["arg"].Value.Trim();
        if (e.Fn is "tolabel" or "format")
        {
            var inner = ParseExpr(plan, arg, false);
            inner.Formatted = e.Fn == "format";
            inner.Labeled = e.Fn == "tolabel" && e.Alias != null;
            inner.Alias = e.Alias;
            return inner;
        }
        if (!Aggregates.Contains(e.Fn) && !DateFunctions.Contains(e.Fn)) throw new Unsupported();
        if (arg.Length == 0)
        {
            if (e.Fn != "count") throw new Unsupported();
            return e;
        }
        e.Arg = ParseExpr(plan, arg, false);
        if (e.Arg.IsAggregate || (e.Arg.Fn != null && e.Fn != "grouping")) throw new Unsupported();
        e.Field = e.Arg.Field;
        if (e.Fn is "sum" or "avg" && e.Field.getType() is not (DisplayType.INTEGER or DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.LONG))
        {
            CheckSummable(e.Fn, e.Arg);
            throw new Unsupported();
        }
        return e;
    }

    private static List<AggregateResult> Evaluate(Plan plan, SoqlCompat.Shape shape)
    {
        var groupBy = shape.Get("GROUP BY");
        if (groupBy != null)
        {
            var set = GroupSet.Match(groupBy);
            if (set.Success)
            {
                plan.Mode = set.Groups[1].Value.ToUpperInvariant();
                groupBy = set.Groups[2].Value;
            }
            foreach (var item in SoqlCompat.Split(groupBy))
            {
                var key = ParseExpr(plan, item, false);
                if (key.IsAggregate) throw new Unsupported();
                plan.Keys.Add(key);
            }
            if (plan.Mode != null && plan.Keys.Count > 3) throw new QueryException("GROUP BY " + plan.Mode + " supports up to three fields");
        }

        var index = 0;
        foreach (var item in SoqlCompat.Split(shape.Select))
        {
            var e = ParseExpr(plan, item, true);
            if (e.Fn == "grouping" && (plan.Mode == null || KeyIndex(plan, e.Arg) < 0)) throw new QueryException("GROUPING() requires a field in GROUP BY ROLLUP or CUBE");
            if (!e.IsAggregate && KeyIndex(plan, e) < 0) throw new Unsupported();
            e.Alias ??= e.Fn == null ? e.Name : "expr" + index++;
            plan.Selected.Add(e);
        }

        Func<Group, bool> having = null;
        if (shape.Has("HAVING")) having = new Having(plan, shape.Get("HAVING")).Parse();

        var order = new List<(Expr Expr, bool Desc, bool NullsLast)>();
        if (shape.Has("ORDER BY"))
        {
            foreach (var item in SoqlCompat.Split(shape.Get("ORDER BY")))
            {
                var m = OrderPattern.Match(item);
                if (!m.Success) throw new Unsupported();
                var key = ParseExpr(plan, m.Groups["expr"].Value, false);
                var desc = SoqlCompat.Same(m.Groups["dir"].Value, "DESC");
                order.Add((key, desc, key.Fn == null && plan.Mode == null && OrgACompat.NullsLastDescending(key.Field) ? desc : SoqlCompat.Same(m.Groups["nulls"].Value, "LAST")));
            }
        }

        var limit = SoqlCompat.Count(shape.Get("LIMIT"), plan.Binds);
        var offset = SoqlCompat.Count(shape.Get("OFFSET"), plan.Binds);
        if ((shape.Has("LIMIT") && limit == null) || (shape.Has("OFFSET") && offset == null)) throw new Unsupported();

        var fetch = new StringBuilder("SELECT Id");
        foreach (var path in plan.Paths)
        {
            // Dotted paths are read from storage.
            if (!path.Contains('.') && !SoqlCompat.Same(path, "Id")) fetch.Append(", ").Append(path);
        }
        fetch.Append(" FROM ").Append(shape.From);
        if (shape.Has("USING SCOPE")) fetch.Append(" USING SCOPE ").Append(shape.Get("USING SCOPE"));
        if (shape.Has("WHERE")) fetch.Append(" WHERE ").Append(shape.Get("WHERE"));
        var rows = SoqlCompat.Fetch(fetch.ToString(), plan.Binds) ?? new List<SObject>();

        IEnumerable<Group> groups = Arrange(plan, Build(plan, rows));
        if (having != null) groups = groups.Where(having).ToList();
        if (order.Count > 0)
        {
            var sorted = groups.Select(g => (Group: g, Values: order.Select(o => Value(plan, g, o.Expr)).ToArray())).ToList();
            var ranks = order.Select(o => RanksOf(o.Expr)).ToArray();
            var comparer = Comparer<(Group Group, object[] Values)>.Create((a, b) =>
            {
                for (var i = 0; i < order.Count; i++)
                {
                    object x = a.Values[i], y = b.Values[i];
                    if (x == null && y == null) continue;
                    if (x == null) return order[i].NullsLast ? 1 : -1;
                    if (y == null) return order[i].NullsLast ? -1 : 1;
                    var c = CompareBy(ranks[i], x, y);
                    if (c != 0) return order[i].Desc ? -c : c;
                }
                return 0;
            });
            groups = sorted.OrderBy(s => s, comparer).Select(s => s.Group).ToList();
        }
        if (offset != null) groups = groups.Skip(offset.Value);
        if (limit != null) groups = groups.Take(limit.Value);

        var results = new List<AggregateResult>();
        foreach (var g in groups)
        {
            var result = new AggregateResult { Complete = true };
            foreach (var e in plan.Selected) result.put(e.Alias, e.Formatted ? SoqlFormat.Aggregate(e.Fn, e.Field, Value(plan, g, e)) : e.Fn is "sum" or "avg" ? OrgACompat.Aggregate(Value(plan, g, e)) : W23BExtremum(e, Value(plan, g, e)));
            foreach (var e in plan.Selected) NoteColumn(result, e);
            results.Add(result);
        }
        return results;
    }

    private static int KeyIndex(Plan plan, Expr e) => plan.Keys.FindIndex(k => k.Key == e.Key);

    private static List<Group> Build(Plan plan, List<SObject> rows)
    {
        var n = plan.Keys.Count;
        var groups = new List<Group>();
        if (n == 0)
        {
            var all = new Group { Keys = Array.Empty<object>(), Rolled = Array.Empty<bool>() };
            all.Rows.AddRange(rows);
            groups.Add(all);
            return groups;
        }

        var keyed = rows.Select(r => (Row: r, Keys: plan.Keys.Select(k => GroupKey(r, k)).ToArray())).ToList();
        var masks = new List<int>();
        if (plan.Mode == "ROLLUP") for (var keep = n; keep >= 0; keep--) masks.Add((1 << keep) - 1);
        else if (plan.Mode == "CUBE")
        {
            // Masks list kept keys; the most detailed groups come first.
            for (var mask = (1 << n) - 1; mask >= 0; mask--) masks.Add(mask);
            masks = new List<int>(masks.OrderByDescending(mask => global::System.Numerics.BitOperations.PopCount((uint)mask)).ThenBy(mask => mask));
        }
        else masks.Add((1 << n) - 1);

        foreach (var mask in masks)
        {
            var index = new Dictionary<string, Group>();
            foreach (var (row, keys) in keyed)
            {
                var rolled = Enumerable.Range(0, n).Select(i => (mask & (1 << i)) == 0).ToArray();
                var values = Enumerable.Range(0, n).Select(i => rolled[i] ? null : keys[i]).ToArray();
                var id = string.Join("\u0001", values.Select(SoqlCompat.Key));
                if (!index.TryGetValue(id, out var g))
                {
                    index[id] = g = new Group { Keys = values, Rolled = rolled };
                    groups.Add(g);
                }
                g.Rows.Add(row);
            }
        }
        return groups;
    }

    private static object Read(SObject row, Expr e)
    {
        if (e.Fn != null)
        {
            var inner = Read(row, e.Arg);
            return inner == null ? null : Wide11BSoql.DateFunction(e.Fn, inner);
        }
        if (e.Path.Contains('.')) return SoqlCompat.Read(SoqlCompat.Stored(row.Id) ?? row, e.Path);
        return row.get(e.Name) ?? (row.isSet(e.Name) ? null : SoqlCompat.Stored(row.Id)?.get(e.Name));
    }

    private static object Value(Plan plan, Group g, Expr e)
    {
        if (!e.IsAggregate)
        {
            var k = KeyIndex(plan, e);
            if (k >= 0) return g.Keys[k];
            return g.Rows.Count == 0 ? null : Read(g.Rows[0], e);
        }
        if (e.Fn == "grouping") return g.Rolled[KeyIndex(plan, e.Arg)] ? 1 : 0;
        if (e.Arg == null) return g.Rows.Count;
        var values = g.Rows.Select(r => Read(r, e.Arg)).Where(v => v != null).ToList();
        switch (e.Fn)
        {
            case "count": return values.Count;
            case "count_distinct": return values.Select(SoqlCompat.Key).Distinct().Count();
            case "sum": return values.Count == 0 ? null : values.Sum(SoqlCompat.Number);
            case "avg": return values.Count == 0 ? null : values.Sum(SoqlCompat.Number) / values.Count;
        }
        object best = null;
        var ranks = values.Count > 1 ? RanksOf(e) : null;
        foreach (var v in values)
        {
            if (best == null || (e.Fn == "max" ? CompareBy(ranks, v, best) > 0 : CompareBy(ranks, v, best) < 0)) best = v;
        }
        return best != null && SoqlCompat.IsNumber(best) ? SoqlCompat.Number(best) : best;
    }

    private sealed class Having
    {
        private static readonly Regex Token = new(@"\s*(?:(?<str>'(?:\\.|[^'\\])*')|(?<bind>:\s*[A-Za-z_][\w.]*)|(?<num>-?\d+(?:\.\d+)?)|(?<op><=|>=|!=|<>|=|<|>)|(?<p>[(),])|(?<id>[A-Za-z_][\w.]*))", RegexOptions.Compiled);
        private readonly Plan plan;
        private readonly List<(string Kind, string Text)> tokens = new();
        private int at;

        public Having(Plan plan, string text)
        {
            this.plan = plan;
            text = text.Trim();
            for (var i = 0; i < text.Length;)
            {
                var m = Token.Match(text, i);
                if (!m.Success || m.Index != i) throw new Unsupported();
                var kind = new[] { "str", "bind", "num", "op", "p", "id" }.First(k => m.Groups[k].Success);
                tokens.Add((kind, m.Groups[kind].Value));
                i += m.Length;
            }
        }

        private string Peek => at < tokens.Count ? tokens[at].Text : "";
        private bool Is(string word) => at < tokens.Count && tokens[at].Kind != "str" && SoqlCompat.Same(tokens[at].Text, word);
        private bool Take(string word) { if (!Is(word)) return false; at++; return true; }
        private void Expect(string word) { if (!Take(word)) throw new Unsupported(); }

        public Func<Group, bool> Parse()
        {
            var f = Or();
            if (at != tokens.Count) throw new Unsupported();
            return f;
        }

        private Func<Group, bool> Or()
        {
            var left = And();
            while (Take("OR")) { var l = left; var r = And(); left = g => l(g) || r(g); }
            return left;
        }

        private Func<Group, bool> And()
        {
            var left = Term();
            while (Take("AND")) { var l = left; var r = Term(); left = g => l(g) && r(g); }
            return left;
        }

        private Func<Group, bool> Term()
        {
            if (Take("NOT")) { var inner = Term(); return g => !inner(g); }
            if (Take("(")) { var inner = Or(); Expect(")"); return inner; }
            if (at >= tokens.Count || tokens[at].Kind != "id") throw new Unsupported();
            var text = tokens[at++].Text;
            if (Is("("))
            {
                var depth = 0;
                do
                {
                    if (at >= tokens.Count) throw new Unsupported();
                    if (Is("(")) depth++;
                    if (Is(")")) depth--;
                    text += tokens[at++].Text;
                } while (depth > 0);
            }
            var e = ParseExpr(plan, text, false);

            var negate = Take("NOT");
            if (Take("IN"))
            {
                var options = new List<object>();
                if (Take("("))
                {
                    do options.Add(Literal()); while (Take(","));
                    Expect(")");
                }
                else
                {
                    var bound = Literal();
                    if (bound is global::System.Collections.IEnumerable items && bound is not string) options.AddRange(items.Cast<object>());
                    else options.Add(bound);
                }
                return g => { var v = Value(plan, g, e); return options.Any(o => Test(v, "=", o)) != negate; };
            }
            if (negate) throw new Unsupported();
            string op;
            if (Take("LIKE")) op = "LIKE";
            else if (at < tokens.Count && tokens[at].Kind == "op") op = tokens[at++].Text;
            else throw new Unsupported();
            var literal = Literal();
            return g => Test(Value(plan, g, e), op, literal);
        }

        private object Literal()
        {
            if (at >= tokens.Count) throw new Unsupported();
            var (kind, text) = tokens[at++];
            switch (kind)
            {
                case "str": return Regex.Replace(text.Substring(1, text.Length - 2), @"\\(['""\\])", "$1");
                case "num": return decimal.Parse(text, CultureInfo.InvariantCulture);
                case "bind":
                    if (SoqlCompat.TryBind(plan.Binds, text.Substring(1).Trim(), out var v)) return v;
                    throw new Unsupported();
                case "id":
                    return text.ToLowerInvariant() switch { "null" => null, "true" => true, "false" => false, _ => throw new Unsupported() };
            }
            throw new Unsupported();
        }

        private static bool Test(object v, string op, object literal)
        {
            if (op is "!=" or "<>") return !Test(v, "=", literal);
            if (op == "=" && (v == null || literal == null)) return v == null && literal == null;
            if (v == null || literal == null) return false;
            if (op == "LIKE") return SoqlCompat.Like(v, literal);
            if (v is ID) literal = ID.valueOf(literal.ToString());
            var c = SoqlCompat.Compare(v, literal);
            return op switch { "=" => c == 0, "<" => c < 0, ">" => c > 0, "<=" => c <= 0, ">=" => c >= 0, _ => false };
        }
    }
}
