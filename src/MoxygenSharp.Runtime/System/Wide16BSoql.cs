using System.Text.RegularExpressions;

namespace Apex.System;

// Checks dynamic SOQL the way the platform does and words its complaints alike.
internal static partial class Wide16BSoql
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private static readonly bool Lenient = Environment.GetEnvironmentVariable("MOXYGEN_LENIENT_SOQL") == "1";
    private static readonly global::System.Collections.Concurrent.ConcurrentDictionary<string, bool> Valid = new();

    private const string DateFns = "CALENDAR_MONTH|CALENDAR_YEAR|CALENDAR_QUARTER|DAY_IN_MONTH|DAY_IN_WEEK|DAY_IN_YEAR|DAY_ONLY|FISCAL_MONTH|FISCAL_QUARTER|FISCAL_YEAR|HOUR_IN_DAY|WEEK_IN_MONTH|WEEK_IN_YEAR";
    private static readonly Regex Name = new(@"^[A-Za-z_]\w*$", RegexOptions.Compiled);
    private static readonly Regex PathName = new(@"^[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*$", RegexOptions.Compiled);
    private static readonly Regex BareCount = new(@"^COUNT\s*\(\s*\)$", I);
    private static readonly Regex AliasedCount = new(@"^COUNT\s*\(\s*\)\s*([A-Za-z_]\w*)$", I);
    private static readonly Regex AggCall = new(@"^(COUNT|COUNT_DISTINCT|SUM|AVG|MIN|MAX)\s*\(\s*([A-Za-z_][\w.]*)\s*\)(?:\s*([A-Za-z_]\w*))?$", I);
    private static readonly Regex DateCall = new(@"^(" + DateFns + @")\s*\(\s*([A-Za-z_]\w*)\s*\)(?:\s*([A-Za-z_]\w*))?$", I);
    private static readonly Regex AnyDateCall = new(@"(?<![\w.:])(" + DateFns + @")\s*\(\s*([A-Za-z_]\w*)\s*\)", I);
    private static readonly Regex Alias = new(@"^([A-Za-z_][\w.]*)\s+([A-Za-z_]\w*)$", RegexOptions.Compiled);
    private static readonly Regex OrderItem = new(@"^([A-Za-z_][\w.]*)(?:\s+(?:ASC|DESC))?(?:\s+NULLS\s+(?:FIRST|LAST))?$", I);
    private static readonly Regex HavingItem = new(@"(?:^|\(|\bAND\b|\bOR\b|\bNOT\b)\s*([A-Za-z_][\w.]*)\s*(?:!=|<>|<=|>=|=|<|>|\s(?:NOT\s+)?(?:IN|LIKE)\b)", I);
    private static readonly Regex Filter = new(@"(?<![\w.:$])(?<f>[A-Za-z_]\w*)\s*(?<op><=|>=|!=|<>|=|<|>|\s(?:NOT\s+)?(?:LIKE|IN)\b|\s(?:INCLUDES|EXCLUDES)\b)\s*(?<v>' *'|-?\d+(?:\.\d+)?(?![\w.:-])|[A-Za-z_]\w*(?![\w.:(])|\((?!\s*SELECT\b)[^()]*\))", I);
    private static readonly Regex Literal = new(@"^(?:' *'|-?\d+(?:\.\d+)?|[A-Za-z_]\w*)$", RegexOptions.Compiled);
    private static readonly Regex Logic = new(@"(?<![\w.:])(AND|OR|NOT)(?![\w.])(?!\s+(?:IN|LIKE)\b)", I);
    private static readonly Regex Join = new(@"\bIN\s*\(\s*SELECT\b", I);
    private static readonly Regex Inner = new(@"\(\s*SELECT\b", I);
    private static readonly Regex DateWord = new(@"^(?:YESTERDAY|TODAY|TOMORROW|(?:LAST|THIS|NEXT)_(?:WEEK|MONTH|QUARTER|YEAR|FISCAL_QUARTER|FISCAL_YEAR)|(?:LAST|NEXT)_90_DAYS)$", I);
    private static readonly string[] Order = { "USING SCOPE", "WHERE", "WITH", "GROUP BY", "HAVING", "ORDER BY", "LIMIT", "OFFSET" };

    private static QueryException Unexpected(string token) => new($"unexpected token: '{token}'");
    private static QueryException NoColumn(string name, string target) =>
        new($"No such column '{name}' on entity '{target}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.");

    internal static T Run<T>(string soql, bool count, Func<T> run)
    {
        if (Lenient || soql == null || LocalDatabase.QueryHandler == null) return run();
        if (soql.Contains("count", StringComparison.OrdinalIgnoreCase) || count) Wide7BCompat.CheckQuery(soql);
        Check(soql, count);
        try { return run(); }
        catch (global::System.Exception e) when (e.Message == "COUNT() and ORDER BY may not be used together") { throw new UnexpectedException(e.Message); }
        catch (global::System.Exception e) when (Reword(soql, e) is { } text) { throw new QueryException(text); }
    }

    // ---------- Syntax ----------

    private static void Check(string soql, bool count)
    {
        var key = (count ? "c" : "q") + soql;
        if (Valid.ContainsKey(key)) return;
        var text = soql.Trim();
        if (text.Length == 0) throw Unexpected("<EOF>");
        var masked = DataCompatRuntime.Mask(text);
        Match m;
        if ((m = Regex.Match(masked, @"^(SELECT\s+FROM)\b", RegexOptions.IgnoreCase)).Success) throw Unexpected(m.Groups[1].Value);
        if (Regex.IsMatch(masked, @"^SELECT(?:\s+[\w.]+)?$", RegexOptions.IgnoreCase) || Regex.IsMatch(masked, @"^SELECT\s+[\w.,\s]+\sFROM$", RegexOptions.IgnoreCase)) throw Unexpected("<EOF>");

        var shape = SoqlCompat.Parse(ProjectNamespace.LocalQuery(text));
        if (shape != null && Name.IsMatch(shape.From))
        {
            Syntax(shape);
            var bare = BareCount.IsMatch(shape.Select);
            if (count && !bare && !Regex.IsMatch(shape.Select, @"^COUNT\s*\(\s*\)", RegexOptions.IgnoreCase) && LocalDatabase.CountHandler != null)
                throw new QueryException("Use query() for non-count queries");
            if (bare && shape.Has("GROUP BY")) throw new QueryException("COUNT() cannot be used with GROUP BY - use COUNT(Id) instead");
            if (!count && bare && !SoqlCompat.Same(shape.From, "UserRecordAccess")) throw new QueryException("use countQuery() for [select count()...] queries");
            if (shape.Alias == null && Known(shape.From) is { } target)
            {
                CheckEdges(target, shape);
                CheckRelations(target, shape, false);
                if (shape.Get("WHERE") is { } where) Where(target, where);
                Grouping(target, shape);
                if (!shape.Has("GROUP BY") && shape.Get("ORDER BY") is { } order)
                    foreach (var item in SoqlCompat.Split(order))
                        if ((m = OrderItem.Match(item)).Success && Name.IsMatch(m.Groups[1].Value) && Describe(target, m.Groups[1].Value) is { } f && (f.Long || f.Type == "address"))
                            throw new QueryException($"field '{f.Name}' can not be sorted in a query call");
            }
        }
        if (Valid.Count > 5000) Valid.Clear();
        Valid.TryAdd(key, true);
    }

    private static void Syntax(SoqlCompat.Shape shape)
    {
        var flat = SoqlCompat.Flat(DataCompatRuntime.Mask(shape.Select));
        if (flat.EndsWith(',')) throw Unexpected(Regex.Match(shape.Text, @"\bFROM\b", RegexOptions.IgnoreCase).Value);
        if (AliasedCount.Match(shape.Select) is { Success: true } c) throw Unexpected(c.Groups[1].Value);
        if (!flat.Contains('(') && !shape.Has("GROUP BY") && !Regex.IsMatch(flat, @"\bTYPEOF\b", RegexOptions.IgnoreCase))
            foreach (var item in SoqlCompat.Split(shape.Select))
                if (Alias.IsMatch(item)) throw new QueryException("only aggregate expressions use field aliasing");

        var last = -1;
        foreach (var (name, body) in shape.Clauses)
        {
            var at = Array.IndexOf(Order, name);
            if (at < 0 || name == "WITH") continue;
            if (at <= last || name == "HAVING" && !shape.Has("GROUP BY"))
            {
                var word = Regex.Matches(shape.Text, @"\b" + name.Split(' ')[0] + @"\b", RegexOptions.IgnoreCase).Cast<Match>().LastOrDefault();
                throw Unexpected(word?.Value ?? name);
            }
            last = at;
            if (body.Length == 0 && ReferenceEquals(body, shape.Clauses[^1].Body) && shape.Clauses[^1].Name == name) throw Unexpected("<EOF>");
            if (name is "LIMIT" or "OFFSET")
            {
                if (Regex.IsMatch(body, @"^-\d+$")) throw Negative(name);
                if (Regex.IsMatch(body, @"^\d+\.\d+$")) throw Unexpected(body);
            }
        }
        if (shape.Get("WHERE") is { } where)
        {
            var masked = DataCompatRuntime.Mask(where);
            var depth = 0;
            foreach (var ch in masked)
            {
                if (ch == '(') depth++;
                else if (ch == ')' && --depth < 0) throw Unexpected(")");
            }
            if (depth > 0) return;
            CheckLogic(masked, 0, masked.Length, false, false);
        }
    }

    private static QueryException Negative(string clause) =>
        new(clause == "LIMIT" ? "Limit must be a non-negative value" : "SOQL offset must be a non-negative value");

    private static void CheckLogic(string masked, int start, int end, bool nested, bool negated)
    {
        string seen = null;
        var leadingNot = false;
        var joined = false;
        var groups = new List<(int, int, bool)>();
        var from = start;
        var not = false;
        var i = start;
        var first = true;
        while (i < end)
        {
            var ch = masked[i];
            if (char.IsWhiteSpace(ch)) { i++; continue; }
            if (ch == '(')
            {
                var close = SoqlCompat.Close(masked, i);
                if (close < 0) return;
                if (Inner.Match(masked, i) is { Success: true } s && s.Index == i) { if (Join.IsMatch(masked[from..close])) joined = true; }
                else if (i > from && Regex.IsMatch(masked[from..i], @"(?:^|\s|\))(?:NOT\s*)?$", RegexOptions.IgnoreCase) || masked[from..i].Trim().Length == 0) groups.Add((i, close, not));
                first = false;
                i = close + 1;
                continue;
            }
            var m = Logic.Match(masked, i);
            var paren = masked.IndexOf('(', i);
            if (!m.Success || m.Index >= end || paren >= 0 && paren < m.Index)
            {
                first = false;
                if (paren < 0 || paren >= end) break;
                i = paren;
                continue;
            }
            var word = m.Value;
            if (SoqlCompat.Same(word, "NOT"))
            {
                if (!first && !nested) throw Unexpected(word);
                if (first) leadingNot = true;
                not = true;
            }
            else
            {
                if (leadingNot || seen != null && !SoqlCompat.Same(seen, word))
                    throw start > 0 ? new QueryException($"missing value at '{word}'") : Unexpected(word);
                seen = word;
                from = m.Index + m.Length;
            }
            first = false;
            i = m.Index + m.Length;
        }
        var or = SoqlCompat.Same(seen, "OR");
        if (joined)
        {
            if (negated || leadingNot) throw new QueryException("'NOT' operator cannot be combined with semi/anti join subqueries");
            if (nested && !LoneJoin(masked, start, end)) throw new QueryException("Semi join sub-selects are only allowed at the top level WHERE expressions and not in nested WHERE expressions.");
            if (or) throw new QueryException("Semi join sub-selects are not allowed with the 'OR' operator");
        }
        foreach (var (a, b, n) in groups) CheckLogic(masked, a + 1, b, nested || seen != null, negated || n);
    }

    // ---------- Fields ----------

    private sealed record Info(string Name, string Type, bool Long);

    private static string Known(string from)
    {
        if (!SchemaCatalog.Contains(from) || Wide7BCompat.IsPhantom(from)) return null;
        var target = SchemaCatalog.GetType(from).getDescribe().getName();
        if (target.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
            return ObjectMetadata.For(target) == null || ProjectNamespace.Prefix != null || !Wide16BDml.Custom(target) ? null : target;
        return OrgACompat.Object(target) == null ? null : target;
    }

    // Only fields whose declared type is certain take part.
    private static Info Describe(string target, string name)
    {
        var f = SoqlCompat.Field(target, name);
        if (f == null) return null;
        if (f.Metadata is { } meta)
        {
            if (meta.IsNameField || f.isCalculated()) return null;
            var type = (meta.Type ?? "").ToLowerInvariant() switch
            {
                "text" or "email" or "phone" or "url" or "picklist" or "autonumber" => "string",
                "longtextarea" or "html" => "long",
                "number" or "currency" or "percent" => "double",
                "checkbox" => "boolean",
                "date" => "date",
                "datetime" => "dateTime",
                "multiselectpicklist" => "multipicklist",
                _ => null
            };
            return type == null ? null : type == "long" ? new Info(f.getName(), "string", true) : new Info(f.getName(), type, false);
        }
        var org = OrgACompat.Find(target, name);
        if (org == null) return null;
        return org.Type switch
        {
            "string" or "email" or "phone" or "url" or "picklist" => new Info(f.getName(), "string", false),
            "textarea" => new Info(f.getName(), "string", !org.Has(OrgACompat.F.Filterable)),
            "int" => new Info(f.getName(), "integer", false),
            "double" or "currency" or "percent" => new Info(f.getName(), "double", false),
            "boolean" or "date" or "address" => new Info(f.getName(), org.Type, false),
            "datetime" => new Info(f.getName(), "dateTime", false),
            _ => null
        };
    }

    private static void CheckDateCall(string target, Match m)
    {
        if (Describe(target, m.Groups[2].Value) is not { } f) return;
        var fn = m.Groups[1].Value.ToUpperInvariant();
        if (f.Type == "dateTime") return;
        if (f.Type == "date") { if (fn == "DAY_ONLY") throw new QueryException("only datetime fields support: DAY_ONLY"); return; }
        throw new QueryException($"field {f.Name} does not support date function {fn}");
    }

    private static void Where(string target, string where)
    {
        var masked = DataCompatRuntime.Mask(where);
        for (var s = Inner.Match(masked); s.Success; s = Inner.Match(masked))
        {
            var end = SoqlCompat.Close(masked, s.Index);
            if (end < 0) return;
            masked = masked[..s.Index] + new string(' ', end - s.Index + 1) + masked[(end + 1)..];
        }
        if (masked.Contains('_')) foreach (Match d in AnyDateCall.Matches(masked)) CheckDateCall(target, d);
        foreach (Match m in Filter.Matches(masked))
        {
            var field = m.Groups["f"].Value;
            if (Describe(target, field) is not { } f) continue;
            var op = m.Groups["op"].Value.Trim().ToUpperInvariant();
            if (f.Long) throw new QueryException($"field '{f.Name}' can not be filtered in a query call");
            if (f.Type == "address") throw new QueryException("Address fields can only be filtered using Distance expressions");
            if (op is "INCLUDES" or "EXCLUDES")
            {
                if (f.Type != "multipicklist") throw new QueryException("includes or excludes operator only valid on multipicklist field");
                continue;
            }
            if (f.Type == "multipicklist") continue;
            var v = m.Groups["v"].Value;
            var list = op.EndsWith("IN");
            if (list != v.StartsWith('(')) continue;
            foreach (var item in list ? v[1..^1].Split(',').Select(x => x.Trim()) : new[] { v })
                if (Literal.IsMatch(item)) CheckLiteral(field, f.Type, item);
        }
    }

    private static void CheckLiteral(string field, string type, string v)
    {
        var quoted = v[0] == '\'';
        var number = !quoted && (v[0] == '-' || char.IsDigit(v[0]));
        var flag = SoqlCompat.Same(v, "true") || SoqlCompat.Same(v, "false");
        if (!quoted && !number && !flag && !DateWord.IsMatch(v)) return;
        var ok = type switch
        {
            "string" => quoted,
            "integer" => number && !v.Contains('.'),
            "double" => number,
            "boolean" => flag,
            _ => !quoted && !number && !flag
        };
        if (!ok) throw new QueryException($"value of filter criterion for field '{field}' must be of type {type} and should {(type == "string" ? "" : "not ")}be enclosed in quotes");
    }

    private static void Grouping(string target, SoqlCompat.Shape shape)
    {
        var grouped = shape.Has("GROUP BY");
        if (!grouped && !shape.Select.Contains('(')) return;
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var simple = true;
        var groupBy = shape.Get("GROUP BY") ?? "";
        var set = Regex.Match(groupBy, @"^(?:ROLLUP|CUBE)\s*\((.*)\)$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        if (grouped)
            foreach (var k in SoqlCompat.Split(set.Success ? set.Groups[1].Value : groupBy))
            {
                if (DateCall.Match(k) is { Success: true } d) { CheckDateCall(target, d); continue; }
                if (!PathName.IsMatch(k)) { simple = false; continue; }
                if (Name.IsMatch(k) && Describe(target, k) is { Long: true } f) throw new QueryException($"field '{f.Name}' can not be grouped in a query call");
                if (Name.IsMatch(k)) CheckGroupable(target, k);
                keys.Add(k);
            }

        var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var plain = new List<string>();
        var aggregated = false;
        var index = 0;
        foreach (var item in SoqlCompat.Split(shape.Select))
        {
            Match m;
            if (PathName.IsMatch(item)) { plain.Add(item); continue; }
            if ((m = Alias.Match(item)).Success) { plain.Add(m.Groups[1].Value); aliases.Add(m.Groups[2].Value); continue; }
            if ((m = AggCall.Match(item)).Success)
            {
                aggregated = true;
                aliases.Add(m.Groups[3].Success ? m.Groups[3].Value : "expr" + index++);
                var fn = m.Groups[1].Value.ToUpperInvariant();
                var arg = m.Groups[2].Value;
                if (Name.IsMatch(arg) && Describe(target, arg) is { } f && (f.Long || fn is "SUM" or "AVG" && f.Type is not ("integer" or "double")))
                    throw new QueryException($"field {arg} does not support aggregate operator {fn}");
                W23BCheckAggregated(target, fn, arg, keys);
                continue;
            }
            if ((m = DateCall.Match(item)).Success) { CheckDateCall(target, m); aliases.Add(m.Groups[3].Success ? m.Groups[3].Value : "expr" + index++); continue; }
            if ((m = Regex.Match(item, @"^GROUPING\s*\(\s*\w+\s*\)\s*(\w*)$", RegexOptions.IgnoreCase)).Success) { aggregated = true; aliases.Add(m.Groups[1].Length > 0 ? m.Groups[1].Value : "expr" + index++); continue; }
            simple = false;
        }
        W23BCheckHavingAggregates(target, shape, keys);
        if (!simple || !grouped && !aggregated) return;

        string Ungrouped(string path)
        {
            if (keys.Contains(path)) return null;
            var f = SoqlCompat.Describe(target, path, out var poly);
            return f == null || poly ? null : f.getName();
        }
        bool IsAlias(string path) => aliases.Contains(path) && SoqlCompat.Field(target, path) == null;

        foreach (var p in plain) if (Ungrouped(p) is { } n) throw new QueryException("Field must be grouped or aggregated: " + n);
        if (shape.Get("HAVING") is { } having)
            foreach (Match m in HavingItem.Matches(DataCompatRuntime.Mask(having)))
            {
                var p = m.Groups[1].Value;
                if (IsAlias(p)) throw NoColumn(p, target);
                if (Ungrouped(p) != null) throw new QueryException("HAVING expression must be grouped or aggregated");
            }
        if (shape.Get("ORDER BY") is { } order)
            foreach (var item in SoqlCompat.Split(order))
            {
                if (OrderItem.Match(item) is not { Success: true } m) continue;
                var p = m.Groups[1].Value;
                if (IsAlias(p)) throw NoColumn(p, target);
                if (Ungrouped(p) is { } n) throw new QueryException("Ordered field must be grouped or aggregated: " + n);
            }
        if (!grouped && shape.Has("LIMIT")) throw new QueryException("Non-grouped query that uses overall aggregate functions cannot also use LIMIT");
    }

    // ---------- Binds ----------

    internal static void CheckBinds(string soql, Map<string, object> binds, bool map)
    {
        if (Lenient || soql == null || binds == null || soql.IndexOf(':') < 0 || LocalDatabase.QueryHandler == null) return;
        if (map)
            foreach (Match m in DataCompatRuntime.Bind.Matches(DataCompatRuntime.Mask(soql)))
            {
                var name = m.Groups[1].Value;
                if (Name.IsMatch(name) && !SoqlCompat.TryBind(binds, name, out _)) throw new QueryException($"Key '{name}' does not exist in the bindMap");
            }
        CheckCounts(soql, binds);
        CheckBindTypes(soql, binds);
    }

    internal static void CheckCounts(string soql, Map<string, object> binds)
    {
        if (Lenient || soql == null || binds == null || binds.size() == 0) return;
        if (soql.IndexOf("limit", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("offset", StringComparison.OrdinalIgnoreCase) < 0) return;
        foreach (Match m in Regex.Matches(DataCompatRuntime.Mask(soql), @"\b(LIMIT|OFFSET)\s+:\s*(\w+)\b", RegexOptions.IgnoreCase))
            if (SoqlCompat.TryBind(binds, m.Groups[2].Value, out var v) && ApexBoxing.Unbox(v) is { } n && SoqlCompat.IsNumber(n) && SoqlCompat.Number(n) < 0)
                throw Negative(m.Groups[1].Value.ToUpperInvariant());
    }

    internal static string Missing(string message, bool map)
    {
        const string prefix = "Missing bind variable: ";
        if (Lenient || message == null || !message.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var name = message.Substring(prefix.Length).Trim();
        return map ? $"Key '{name}' does not exist in the bindMap" : "Variable does not exist: " + name;
    }

    // ---------- Engine errors ----------

    private static string Reword(string soql, global::System.Exception e)
    {
        var message = e.Message ?? "";
        var masked = DataCompatRuntime.Mask(soql);
        if (e is QueryException)
        {
            if (message == "Duplicate field selected" && SoqlCompat.Parse(soql) is { } shape)
            {
                var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in SoqlCompat.Split(shape.Select))
                    if (!seen.TryAdd(item, item)) return "duplicate field selected: " + (SoqlCompat.Field(shape.From, item)?.getName() ?? seen[item]);
                return null;
            }
            if (Regex.IsMatch(message, @"^Invalid field type for (?:INCLUDES|EXCLUDES) operator$")) return "includes or excludes operator only valid on multipicklist field";
            if (!message.StartsWith("Parsing exception") && !message.StartsWith("Error parsing value") && !message.StartsWith("Unkown parsing exception")) return null;
        }
        else if (e.GetType().Name != "ParsingException") return null;

        Match m;
        if ((m = Regex.Match(masked, @"\b[A-Za-z_][\w.]*\s+(?:NOT\s+)?IN\s*\(\s*\)", RegexOptions.IgnoreCase)).Success) return $"unexpected token: '{m.Value}'";
        if ((m = Regex.Match(masked, @"\b[A-Za-z_][\w.]*\s+(?:NOT\s+)?IN\s+'", RegexOptions.IgnoreCase)).Success) return $"unexpected token: '{m.Value}'";
        if ((m = Regex.Match(masked, @"\b[A-Za-z_][\w.]*\s*[~^&|%#?]")).Success) return $"unexpected token: '{m.Value}'";
        if ((m = Regex.Match(masked, @"\bWHERE\s*\)", RegexOptions.IgnoreCase)).Success) return "unexpected token: ')'";
        if ((m = Regex.Match(masked, @",\s*\)")).Success) return "unexpected token: ')'";
        if ((m = Regex.Match(masked, @";")).Success) return "unexpected token: ';'";
        if (Regex.IsMatch(masked, @":\s*$")) return "missing value at '<EOF>'";
        if (masked.Count(c => c == '(') > masked.Count(c => c == ')')) return "missing value at '<EOF>'";
        if (masked.Count(c => c == '\'') % 2 == 1) return "unexpected token: '<EOF>'";
        if ((m = Regex.Match(masked, @"\bWHERE\s+([A-Za-z_][\w.]*)\s*$", RegexOptions.IgnoreCase)).Success) return $"unexpected token: '{m.Groups[1].Value}'";
        if ((m = Regex.Match(masked, @"^\s*SELECT\b[^()]*?(?:\(\s*[\w.]*\s*\)[^()]*?)*?\)\s*([=+*/-])", RegexOptions.IgnoreCase)).Success && !Regex.IsMatch(m.Value, @"\bFROM\b", RegexOptions.IgnoreCase))
            return $"unexpected token: '{m.Groups[1].Value}'";
        if ((m = Regex.Match(masked, @"'\s+[A-Za-z_][\w.]*\s*(=)")).Success) return "unexpected token: '='";
        if ((m = Regex.Match(message, "instead saw \"([^\"]*)\"\\.?$")).Success)
        {
            var saw = m.Groups[1].Value.Trim();
            if (saw.Length == 0) return "unexpected token: '<EOF>'";
            var token = Regex.Match(saw, @"^(?:[A-Za-z_][\w.]*|-?\d+(?:\.\d+)?|.)").Value;
            return $"unexpected token: '{token}'";
        }
        return null;
    }
}

public static partial class SoqlAggregate
{
    // Picklist values compare by their place in the definition.
    private static Dictionary<string, int> RanksOf(Expr e) =>
        e.Fn is null or "min" or "max" && (e.Fn == null || e.Arg?.Fn == null) ? Wide11BSoql.Ranks(e.Field) : null;

    private static int CompareBy(Dictionary<string, int> ranks, object x, object y) =>
        x is string a && y is string b ? (ranks != null ? Wide10BSort.Compare(ranks, a, b) : Wide19BCollation.Compare(a, b)) : SoqlCompat.Compare(x, y);
}
