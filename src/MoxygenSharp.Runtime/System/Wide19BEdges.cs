using System.Text.RegularExpressions;

namespace Apex.System;

// Limits and malformed clauses of relationship queries, semi-joins, date literals and ORDER BY.
internal static partial class Wide16BSoql
{
    private static readonly Regex DeepPath = new(@"(?<![\w.:$])(?<!:\s+)([A-Za-z_]\w*(?:\.[A-Za-z_]\w*){6,})", RegexOptions.Compiled);
    private static readonly Regex CountedDate = new(@"(?<=[=<>(,]\s*)((?:LAST|NEXT)_N_(?:DAYS|WEEKS|MONTHS|QUARTERS|YEARS|FISCAL_QUARTERS|FISCAL_YEARS)|N_(?:DAYS|WEEKS|MONTHS|QUARTERS|YEARS|FISCAL_QUARTERS|FISCAL_YEARS)_AGO)\s*:\s*(-|[A-Za-z_]\w*)", I);
    private static readonly Regex FixedDate = new(@"(?<=[=<>]\s*)([A-Za-z_]\w*)\s*:\s*\d", I);
    private static readonly Regex ShortDate = new(@"(?<=[=<>]\s*)\d{4}-(?:\d(?!\d)|\d{2}-\d(?!\d))", RegexOptions.Compiled);
    private static readonly Regex ZonelessDate = new(@"(?<=[=<>]\s*)\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?=\s*(?:$|\)|(?:AND|OR|ORDER|GROUP|LIMIT|OFFSET)\b))", I);
    private static readonly Regex DateList = new(@"(?<![\w.:])[A-Za-z_][\w.]*\s+(?:NOT\s+)?IN\s*\(([^()']*)\)", I);
    private static readonly Regex PlainDate = new(@"^\d{4}-\d{2}-\d{2}", RegexOptions.Compiled);
    private static readonly Regex OrderCall = new(@"^(format|toLabel|convertCurrency)\s*\(", I);
    private static readonly Regex OrderWords = new(@"^[A-Za-z_][\w.]*(?:\s+[A-Za-z_]\w*)+$", RegexOptions.Compiled);
    private static readonly Regex SemiJoin = new(@"(?<![\w.:])([A-Za-z_]\w*)\s+(?:NOT\s+)?IN\s*\(\s*SELECT\b", I);

    private static void CheckEdges(string target, SoqlCompat.Shape shape)
    {
        if (shape.Select.Contains('('))
            foreach (var item in SoqlCompat.Split(shape.Select))
            {
                if (!item.StartsWith('(') || !item.EndsWith(')') || SoqlCompat.Parse(item[1..^1]) is not { } sub) continue;
                if (sub.Has("FOR UPDATE")) throw Unexpected(ClauseWord(sub, "FOR"));
                if (sub.Has("OFFSET") && (shape.Get("LIMIT") is not { } limit || int.TryParse(limit, out var n) && n > 1))
                    throw new QueryException("SOQL OFFSET clause may not appear in a sub-query where the parent query retrieves more than one record");
            }
        if (shape.Text.Contains('.'))
            foreach (Match m in DeepPath.Matches(DataCompatRuntime.Mask(shape.Text)))
                if (!SoqlCompat.Same(m.Value.Split('.')[0], target))
                    throw new QueryException("cannot query foreign key relationships more than 5 levels away from the root SObject");
        if (shape.Get("WHERE") is { } where)
        {
            var masked = DataCompatRuntime.Mask(where);
            CheckDates(masked);
            if (masked.Contains("select", StringComparison.OrdinalIgnoreCase)) CheckJoins(target, where, masked);
        }
        if (!shape.Has("GROUP BY") && shape.Get("ORDER BY") is { Length: > 0 } order) CheckOrder(shape, order);
    }

    private static string ClauseWord(SoqlCompat.Shape shape, string word) =>
        Regex.Match(DataCompatRuntime.Mask(shape.Text)[shape.FromEnd..], @"\b" + word + @"\b", RegexOptions.IgnoreCase) is { Success: true } m ? m.Value : word;

    private static void CheckJoins(string target, string where, string masked)
    {
        var joins = SemiJoin.Matches(masked);
        if (joins.Count > 2) throw new QueryException("Maximum 2 semi join sub-selects are allowed");
        foreach (Match j in joins)
        {
            var open = j.Index + j.Value.IndexOf('(');
            var end = SoqlCompat.Close(masked, open);
            if (end < 0 || SoqlCompat.Parse(where[(open + 1)..end]) is not { } sub) continue;
            foreach (var (name, _) in sub.Clauses)
                if (name is "ORDER BY" or "GROUP BY" or "OFFSET") throw new QueryException($"missing value at '{ClauseWord(sub, name.Split(' ')[0])}'");
            if (!Name.IsMatch(sub.From)) continue;
            var inner = Known(sub.From);
            if (inner == null)
            {
                if (!SchemaCatalog.Contains(sub.From) && Wide7BCompat.Unknown(sub.From))
                    throw new QueryException($"sObject type '{sub.From}' is not supported. If you are attempting to use a custom object, be sure to append the '__c' after the entity name. Please reference your WSDL or the describe call for the appropriate names.");
                continue;
            }
            if (SoqlCompat.Same(inner, target)) throw new QueryException("The inner and outer selects should not be on the same object type");
            if (inner is "Task" or "Event") throw new QueryException($"Entity '{inner}' is not supported for semi join inner selects");
            if (PathName.IsMatch(sub.Select) && sub.Select.Contains('.'))
                throw new QueryException($"The inner select field '{sub.Select}' cannot have more than one level of relationships");
            if (Name.IsMatch(sub.Select) && Wide7BCompat.Missing(inner, sub.Select) is { } missing) throw missing;
        }
    }

    private static void CheckDates(string masked)
    {
        Match m;
        if (masked.Contains(':'))
        {
            if ((m = CountedDate.Match(masked)).Success)
                throw m.Groups[2].Value == "-" ? Unexpected("-") : new QueryException($"missing value at '{m.Groups[2].Value}'");
            foreach (Match f in FixedDate.Matches(masked)) if (DateWord.IsMatch(f.Groups[1].Value)) throw Unexpected(f.Groups[1].Value);
            if (ZonelessDate.IsMatch(masked)) throw Unexpected(":");
        }
        if (masked.Contains('-') && ShortDate.IsMatch(masked)) throw Unexpected("-");
        if (masked.Contains('(') && masked.Contains('-'))
            foreach (Match l in DateList.Matches(masked))
            {
                var items = l.Groups[1].Value.Split(',').Select(x => x.Trim()).ToArray();
                if (items.Any(PlainDate.IsMatch) && items.Any(x => DateWord.IsMatch(x) || Regex.IsMatch(x, @"^(?:(?:LAST|NEXT)_N_\w+|N_\w+_AGO)\s*:\s*\d+$", RegexOptions.IgnoreCase)))
                    throw new QueryException("cannot mix special dates and regular dates in one IN condition");
            }
    }

    private static void CheckOrder(SoqlCompat.Shape shape, string order)
    {
        var next = shape.Clauses.FindIndex(c => c.Name == "ORDER BY") + 1;
        string After() => next < shape.Clauses.Count ? ClauseWord(shape, shape.Clauses[next].Name.Split(' ')[0]) : "<EOF>";
        if (order.EndsWith(',')) throw Unexpected(After());
        foreach (var item in SoqlCompat.Split(order))
        {
            if (OrderItem.IsMatch(item)) continue;
            if (OrderCall.Match(item) is { Success: true } call)
                throw new QueryException(SoqlCompat.Same(call.Groups[1].Value, "format") ? "formatting is only supported in the SELECT list" : "Invalid aggregate function: " + call.Groups[1].Value);
            if (!OrderWords.IsMatch(item)) continue;
            var w = item.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var i = 1;
            if (IsDirection(w[i])) i++;
            if (i < w.Length && SoqlCompat.Same(w[i], "NULLS"))
            {
                if (i + 1 == w.Length) throw new QueryException($"missing value at '{After()}'");
                if (!SoqlCompat.Same(w[i + 1], "FIRST") && !SoqlCompat.Same(w[i + 1], "LAST")) throw new QueryException($"missing value at '{w[i + 1]}'");
                i += 2;
            }
            if (i < w.Length && (IsDirection(w[i]) || SoqlCompat.Same(w[i], "NULLS"))) throw Unexpected(w[i]);
        }
    }

    private static bool IsDirection(string w) => SoqlCompat.Same(w, "ASC") || SoqlCompat.Same(w, "DESC");

    // Parentheses around a single semi-join do not nest it.
    private static bool LoneJoin(string masked, int start, int end)
    {
        var body = masked[start..end].Trim();
        var m = Regex.Match(body, @"^[A-Za-z_][\w.]*\s+(?:NOT\s+)?IN\s*\(\s*SELECT\b", RegexOptions.IgnoreCase);
        return m.Success && SoqlCompat.Close(body, body.IndexOf('(')) == body.Length - 1;
    }
}

public static partial class Wide7BCompat
{
    internal static bool Unknown(string name) => UnknownObject(name);
    internal static QueryException Missing(string target, string name) => Lacks(target, name) ? NoSuch(name, target) : null;
}

public static partial class SoqlCompat
{
    private static readonly Regex AscOrder = new(@"^([A-Za-z_][\w.]*)(?:\s+ASC)?\s+NULLS\s+LAST$", I);
    private static readonly Regex AnyOrder = new(@"^([A-Za-z_][\w.]*)(?:\s|$)", RegexOptions.Compiled);

    // The first mention of a repeated sort key decides, and standard picklists keep nulls first when ascending.
    private static string TidyOrder(string soql, Shape shape, string target)
    {
        var body = shape.Get("ORDER BY");
        if (target == null || string.IsNullOrEmpty(body) || shape.Has("GROUP BY")) return soql;
        if (!body.Contains(',') && !body.Contains("nulls", StringComparison.OrdinalIgnoreCase)) return soql;
        var items = Split(body);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new List<string>();
        var changed = false;
        foreach (var item in items)
        {
            var key = AnyOrder.Match(item);
            if (key.Success && !seen.Add(key.Groups[1].Value)) { changed = true; continue; }
            var m = AscOrder.Match(item);
            if (m.Success && OrgACompat.NullsLastDescending(Describe(target, m.Groups[1].Value, out _)))
            {
                kept.Add(m.Groups[1].Value + " ASC NULLS FIRST");
                changed = true;
            }
            else kept.Add(item);
        }
        if (!changed) return soql;
        var flat = Flat(DataCompatRuntime.Mask(soql));
        var at = Regex.Match(flat.Substring(shape.FromEnd), @"\bORDER\s+BY\s+", RegexOptions.IgnoreCase);
        if (!at.Success) return soql;
        var start = soql.IndexOf(body, shape.FromEnd + at.Index, StringComparison.Ordinal);
        return start < 0 ? soql : soql.Remove(start, body.Length).Insert(start, string.Join(", ", kept));
    }
}

// ORDER BY compares text in Unicode collation order: punctuation, then digits, then letters.
public static class Wide19BCollation
{
    private static readonly int[] Weights = Build();

    private static int[] Build()
    {
        const string order = "\t\n\r _-,;:!?.'\"()[]{}@*/\\&#%`^+<=>|~$0123456789abcdefghijklmnopqrstuvwxyz";
        var w = new int[128];
        for (var i = 0; i < 128; i++) w[i] = i;
        for (var i = 0; i < order.Length; i++)
        {
            w[order[i]] = 128 + i;
            w[char.ToUpperInvariant(order[i])] = 128 + i;
        }
        return w;
    }

    public static int Compare(string a, string b)
    {
        var n = global::System.Math.Min(a.Length, b.Length);
        for (var i = 0; i < n; i++)
        {
            char x = a[i], y = b[i];
            if (x == y) continue;
            if (x >= 128 || y >= 128) return string.Compare(a, i, b, i, global::System.Math.Max(a.Length, b.Length), StringComparison.OrdinalIgnoreCase);
            var d = Weights[x] - Weights[y];
            if (d != 0) return d;
        }
        return a.Length - b.Length;
    }
}
