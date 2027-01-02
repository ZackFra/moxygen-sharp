using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Apex.System;

// SOQL features layered over the Moxygen engine: query shape, FIELDS(),
// object aliases, date constants, SObject binds, and relationship reads.
public static partial class SoqlCompat
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private const RegexOptions IS = I | RegexOptions.Singleline;

    public static Func<string, Map<string, object>, List<SObject>> Fetch { get; set; }
    public static Func<string, object, object> DateFunction { get; set; }
    public static Action<string> Seed { get; set; }

    private static readonly Regex Select = new(@"^\s*SELECT\b", I);
    private static readonly Regex From = new(@"\bFROM\s+([A-Za-z_][\w.]*)", I);
    private static readonly Regex Clause = new(@"(?<![\w.:])(USING\s+SCOPE|WHERE|WITH|GROUP\s+BY|HAVING|ORDER\s+BY|LIMIT|OFFSET|FOR\s+(?:UPDATE|VIEW|REFERENCE)|UPDATE\s+(?:TRACKING|VIEWSTAT))\b", I);
    private static readonly Regex Subquery = new(@"\(\s*SELECT\b", I);
    private static readonly Regex FieldsCall = new(@"^FIELDS\s*\(\s*(\w+)\s*\)$", I);
    private static readonly Regex AnyFields = new(@"(?<![\w.])FIELDS\s*\(", I);
    private static readonly Regex DateConst = new(@"(?<![\w.:-])\d{4}-\d{2}-\d{2}(?:T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:?\d{2})?)?(?![\w])", I);
    private static readonly Regex Next90 = new(@"(?<![\w.:])NEXT_90_DAYS\b", I);
    private static readonly Regex EqualsBind = new(@"(?<![<>!=])(=|!=|<>)\s*:\s*(\w+)", RegexOptions.Compiled);
    private static readonly Regex Glued = new(@"\)(?=[A-Za-z])", RegexOptions.Compiled);
    private static readonly Regex Path = new(@"(?<![\w.:$])(?<!:\s)([A-Za-z_]\w*)\.([A-Za-z_][\w.]*)", RegexOptions.Compiled);

    internal sealed class Shape
    {
        public string Text, Select, From, Alias;
        public int FromEnd;
        public readonly List<(string Name, string Body)> Clauses = new();
        public string Get(string name) => Clauses.FirstOrDefault(c => c.Name == name).Body;
        public bool Has(string name) => Clauses.Any(c => c.Name == name);
    }

    internal static int Close(string masked, int open)
    {
        var depth = 0;
        for (var i = open; i < masked.Length; i++)
        {
            if (masked[i] == '(') depth++;
            else if (masked[i] == ')' && --depth == 0) return i;
        }
        return -1;
    }

    // Blanks everything inside parentheses.
    internal static string Flat(string masked)
    {
        var chars = masked.ToCharArray();
        var depth = 0;
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '(') { if (depth++ > 0) chars[i] = ' '; }
            else if (chars[i] == ')') { if (--depth > 0) chars[i] = ' '; }
            else if (depth > 0) chars[i] = ' ';
        }
        return new string(chars);
    }

    internal static List<string> Split(string text)
    {
        var flat = Flat(DataCompatRuntime.Mask(text));
        var parts = new List<string>();
        var start = 0;
        for (var i = flat.IndexOf(','); i >= 0; i = flat.IndexOf(',', start))
        {
            parts.Add(text.Substring(start, i - start).Trim());
            start = i + 1;
        }
        parts.Add(text.Substring(start).Trim());
        return parts;
    }

    internal static List<(string Name, string Body)> Clauses(string text, string flat, int start, out int first)
    {
        var found = Clause.Matches(flat, start).Cast<Match>().ToList();
        first = found.Count == 0 ? text.Length : found[0].Index;
        var clauses = new List<(string, string)>();
        for (var i = 0; i < found.Count; i++)
        {
            var begin = found[i].Index + found[i].Length;
            var end = i + 1 < found.Count ? found[i + 1].Index : text.Length;
            clauses.Add((Regex.Replace(found[i].Value.ToUpperInvariant(), @"\s+", " "), text.Substring(begin, end - begin).Trim()));
        }
        return clauses;
    }

    internal static Shape Parse(string soql)
    {
        if (string.IsNullOrWhiteSpace(soql)) return null;
        var flat = Flat(DataCompatRuntime.Mask(soql));
        var select = Select.Match(flat);
        if (!select.Success) return null;
        var from = From.Match(flat, select.Length);
        if (!from.Success) return null;
        var shape = new Shape { Text = soql, Select = soql.Substring(select.Length, from.Index - select.Length).Trim(), From = from.Groups[1].Value, FromEnd = from.Index + from.Length };
        shape.Clauses.AddRange(Clauses(soql, flat, shape.FromEnd, out var first));
        var alias = soql.Substring(shape.FromEnd, first - shape.FromEnd).Trim();
        if (alias.Length > 0) shape.Alias = alias;
        return shape;
    }

    // ---------- Schema ----------

    internal static Map<string, SObjectField> FieldsOf(string target) =>
        SchemaCatalog.Contains(target) ? SchemaCatalog.GetType(target).getDescribe().fields.getMap() : null;

    internal static DescribeFieldResult Field(string target, string name) => FieldsOf(target)?.get(name)?.getDescribe();

    internal static DescribeFieldResult Relationship(string target, string name)
    {
        var fields = FieldsOf(target);
        if (fields == null) return null;
        foreach (var token in fields.Values)
        {
            var field = token.getDescribe();
            if (field.getType() == DisplayType.REFERENCE && Same(field.getRelationshipName(), name)) return field;
        }
        return null;
    }

    internal static ChildRelationship Child(string target, string name) =>
        SchemaCatalog.Contains(target) ? SchemaCatalog.GetType(target).getDescribe().getChildRelationships().FirstOrDefault(c => Same(c.getRelationshipName(), name)) : null;

    internal static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    internal static SObject Stored(object value)
    {
        var id = DataCompatRuntime.AsId(value);
        if (id == null) return null;
        try { return LocalDatabase.GetById(id); }
        catch (global::System.Exception) { return null; }
    }

    // Describes the field at the end of a path; null when the path is unknown.
    internal static DescribeFieldResult Describe(string target, string path, out bool polymorphic)
    {
        polymorphic = false;
        var parts = path.Split('.');
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var rel = Relationship(target, parts[i]);
            var refs = rel?.getReferenceTo();
            if (refs == null || refs.Count == 0) return null;
            polymorphic = refs.Count > 1;
            target = refs[0].ToString();
        }
        var last = parts[^1];
        return Field(target, last) ?? (polymorphic ? Field("Name", last) : null);
    }

    // Reads a field path from storage; a missing parent yields null.
    public static object Read(SObject record, string path)
    {
        if (record == null || path == null) return null;
        var parts = path.Split('.');
        var polymorphic = false;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var rel = Relationship(record.ApiName, parts[i]);
            if (rel == null)
            {
                record = record.getSObject(parts[i]);
            }
            else
            {
                polymorphic = rel.getReferenceTo().Count > 1;
                var id = record.Peek(rel.getName());
                var next = Stored(id);
                if (next == null && id != null && Seed != null)
                {
                    Seed(rel.getReferenceTo()[0].ToString());
                    next = Stored(id);
                }
                record = next;
            }
            if (record == null) return null;
        }
        var last = parts[^1];
        if (polymorphic && Same(last, "Type")) return record.ApiName;
        return record.Peek(last);
    }

    // ---------- Engine hooks ----------

    public static bool Active => DataCompatRuntime.UserQuery;

    // A blank record of the final parent type when a parent on the path is missing.
    public static SObject MissingParent(SObject record, string path)
    {
        if (!Active || record == null || path == null) return null;
        var parts = path.Split('.');
        var target = record.ApiName;
        var missing = false;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var rel = Relationship(target, parts[i]);
            var refs = rel?.getReferenceTo();
            if (refs == null || refs.Count == 0) return null;
            if (!missing)
            {
                record = Stored(record.Peek(rel.getName()));
                missing = record == null;
            }
            target = missing ? refs[0].ToString() : record.ApiName;
        }
        return missing && Field(target, parts[^1]) != null ? SchemaCatalog.NewSObject(target) : null;
    }

    public static bool IsId(object value) => value is ID;

    public static int CompareIds(object left, object right) =>
        string.CompareOrdinal(DataCompatRuntime.AsId(left)?.to15(), DataCompatRuntime.AsId(right)?.to15() ?? Convert.ToString(right));

    public static bool Like(object value, object pattern)
    {
        // LIKE bound to a list matches when any element matches.
        if (pattern is global::System.Collections.IEnumerable items && pattern is not string)
            return items.Cast<object>().Any(item => item != null && Like(value, item));
        var text = Convert.ToString(pattern, CultureInfo.InvariantCulture) ?? "";
        var sb = new StringBuilder(@"\A");
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\\' && i + 1 < text.Length && text[i + 1] is '_' or '%' or '\\' or '\'' or '"') sb.Append(Regex.Escape(text[++i].ToString()));
            else if (c == '%') sb.Append(".*");
            else if (c == '_') sb.Append('.');
            else sb.Append(Regex.Escape(c.ToString()));
        }
        sb.Append(@"\z");
        return Regex.IsMatch(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "", sb.ToString(), RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    }

    // ---------- Binds ----------

    public static object Bind(object value)
    {
        if (value is SObject record) return record.Id;
        if (value is string || value is not global::System.Collections.IEnumerable items) return value;
        List<object> ids = null;
        var index = 0;
        foreach (var item in items)
        {
            if (ids == null && item is SObject)
            {
                ids = new List<object>();
                for (var i = 0; i < index; i++) ids.Add(null);
            }
            if (ids != null) ids.Add(item is SObject s ? s.Id : item);
            index++;
        }
        return ids ?? value;
    }

    private static Map<string, object> Binds(Map<string, object> binds)
    {
        var copy = new Map<string, object>();
        if (binds != null) foreach (var pair in binds) copy[pair.Key] = Bind(pair.Value);
        return copy;
    }

    internal static bool TryBind(Map<string, object> binds, string name, out object value)
    {
        value = null;
        if (binds == null) return false;
        if (binds.TryGetValue(name, out value)) return true;
        foreach (var pair in binds) if (Same(pair.Key, name)) { value = pair.Value; return true; }
        return false;
    }

    internal static int? Count(string body, Map<string, object> binds)
    {
        if (body == null) return null;
        body = body.Trim();
        if (int.TryParse(body, out var n)) return n;
        if (body.StartsWith(':') && TryBind(binds, body.Substring(1).Trim(), out var v) && v != null) return Convert.ToInt32(v);
        return null;
    }

    // ---------- Rewrite ----------

    internal static object ParseDate(string text)
    {
        if (text.Length == 10)
        {
            if (!global::System.DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) throw new QueryException("Invalid date: " + text);
            return new Date(d);
        }
        if (!DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t)) throw new QueryException("Invalid datetime: " + text);
        return new Datetime(t.UtcDateTime);
    }

    public static string Prepare(string soql, ref Map<string, object> binds)
    {
        if (string.IsNullOrWhiteSpace(soql)) return soql;
        binds = Binds(binds);
        Wide10CCompat.FillUserTypes(soql);
        soql = ProjectNamespace.LocalPrefixFilter(soql, binds);
        soql = PrepareWide12B(PrepareDateFilters(Wide4ASoql.Prepare(SoqlWide3.Prepare(NormalizeSpacing(soql), binds), binds), binds), binds);
        // Without translations toLabel() returns the stored value.
        if (soql.Contains("tolabel", StringComparison.OrdinalIgnoreCase))
        {
            // Aliased calls stay intact for SoqlFormat.
            var keepAliased = SoqlFormat.KeepsAliased(soql) || KeepsGroupedLabels(soql);
            soql = Regex.Replace(soql, @"(?<![\w.])toLabel\s*\(\s*([\w.]+)\s*\)" + (keepAliased ? @"(?!\s*(?!from\b|as\b)[A-Za-z_]\w*\s*(?:,|from\b))" : ""), "$1", RegexOptions.IgnoreCase);
        }
        // SOQL treats an empty string literal as null.
        if (soql.Contains("''"))
        {
            var text = soql;
            soql = Regex.Replace(text, @"'(?:\\.|[^'\\])*'", m => m.Length == 2 && Regex.IsMatch(text.Substring(0, m.Index), @"[\w)]\s*(?:=|!=|<>)\s*$") ? "null" : m.Value);
        }
        var masked = DataCompatRuntime.Mask(soql);
        var edits = new List<(int, int, string)>();
        var n = 0;
        foreach (Match m in DateConst.Matches(masked))
        {
            var name = "mxdate" + n++;
            var value = ParseDate(m.Value);
            // The engine compares datetime binds in ISO form.
            binds[name] = value is Datetime t ? t.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) : value;
            edits.Add((m.Index, m.Length, ":" + name));
        }
        // `field = :collection` and `field != :collection` mean IN and NOT IN.
        foreach (Match m in EqualsBind.Matches(masked))
        {
            if (!TryBind(binds, m.Groups[2].Value, out var bound) || bound is string || bound is not global::System.Collections.IEnumerable || bound is global::System.Collections.IDictionary) continue;
            var op = m.Groups[1];
            edits.Add((op.Index, op.Length, op.Value == "=" ? " IN " : " NOT IN "));
        }
        foreach (Match m in Glued.Matches(masked)) edits.Add((m.Index + 1, 0, " "));
        // NEXT_90_DAYS starts tomorrow, like NEXT_N_DAYS:90.
        foreach (Match m in Next90.Matches(masked)) edits.Add((m.Index, m.Length, "NEXT_N_DAYS:90"));
        soql = Apply(soql, edits);
        return SoqlDistance.Rewrite(ResolveNestedJoins(WidenShortIds(Rewrite(soql, null, false), binds), binds), binds);
    }

    private static readonly Regex JoinHead = new(@"\bIN\s*$", I);

    // The engine's semi-join parser stops at the first closing parenthesis.
    private static string ResolveNestedJoins(string soql, Map<string, object> binds)
    {
        if (Fetch == null || soql.IndexOf('(') < 0) return soql;
        var masked = DataCompatRuntime.Mask(soql);
        var edits = new List<(int, int, string)>();
        foreach (var (start, end) in Subqueries(masked))
        {
            if (masked.IndexOf('(', start + 1, end - start - 1) < 0 || !JoinHead.IsMatch(masked.Substring(start > 10 ? start - 10 : 0, start > 10 ? 10 : start))) continue;
            var body = soql.Substring(start + 1, end - start - 1).Trim();
            var shape = Parse(body);
            if (shape == null || !Regex.IsMatch(shape.Select, @"^\w+$")) continue;
            var ids = new List<ID>();
            foreach (var row in Fetch(body, binds) ?? new List<SObject>())
                if (DataCompatRuntime.AsId(row.Peek(shape.Select)) is { } id) ids.Add(id);
            var name = "mxjoin" + edits.Count;
            binds[name] = ids;
            edits.Add((start, end - start + 1, " :" + name));
        }
        return Apply(soql, edits);
    }

    // The engine expects single spaces between tokens; the transpiler can also
    // drop the whitespace after a closing quote or parenthesis.
    internal static string NormalizeSpacing(string soql)
    {
        var masked = DataCompatRuntime.Mask(soql);
        var sb = new StringBuilder(soql.Length + 8);
        var quoted = false;
        for (var i = 0; i < soql.Length; i++)
        {
            var c = masked[i];
            if (!quoted && char.IsWhiteSpace(c))
            {
                while (i + 1 < soql.Length && char.IsWhiteSpace(masked[i + 1])) i++;
                // The engine rejects whitespace between a FROM object and a closing parenthesis.
                if (i + 1 < soql.Length && masked[i + 1] == ')' && Wide5CCompat.EndsFrom(sb.ToString())) continue;
                if (sb.Length > 0 && i + 1 < soql.Length) sb.Append(' ');
                continue;
            }
            sb.Append(soql[i]);
            if (!quoted && c == ')' && i + 1 < soql.Length && char.IsLetter(masked[i + 1])) sb.Append(' ');
            if (c != '\'') continue;
            quoted = !quoted;
            if (!quoted && i + 1 < soql.Length && char.IsLetter(masked[i + 1])) sb.Append(' ');
        }
        return sb.ToString();
    }

    internal static string Apply(string text, List<(int Start, int Length, string Text)> edits)
    {
        if (edits.Count == 0) return text;
        var sb = new StringBuilder(text);
        foreach (var e in edits.OrderByDescending(e => e.Start)) sb.Remove(e.Start, e.Length).Insert(e.Start, e.Text);
        return sb.ToString();
    }

    private static string Rewrite(string soql, string parent, bool child)
    {
        var shape = Parse(soql);
        if (shape == null) return soql;
        // `(SELECT Id FROM Account.Contacts)` names the parent before the relationship.
        if (child && shape.From.IndexOf('.') is > 0 and var dot && Same(shape.From.Substring(0, dot), parent))
        {
            soql = soql.Remove(shape.FromEnd - shape.From.Length, dot + 1);
            shape = Parse(soql);
        }
        var target = child ? Child(parent, shape.From)?.getChildSObject().ToString() : shape.From;

        if (shape.Alias != null && Regex.IsMatch(shape.Alias, @"^[A-Za-z_]\w*$"))
        {
            var edits = new List<(int, int, string)> { (shape.FromEnd, shape.Text.IndexOf(shape.Alias, shape.FromEnd, StringComparison.Ordinal) + shape.Alias.Length - shape.FromEnd, "") };
            foreach (Match m in Path.Matches(Flat(DataCompatRuntime.Mask(soql))))
            {
                if (!Same(m.Groups[1].Value, shape.Alias)) continue;
                edits.Add((m.Index, m.Groups[1].Length + 1, ""));
            }
            // Paths inside parentheses, such as aggregates and grouped conditions.
            var masked = DataCompatRuntime.Mask(soql);
            var flat = Flat(masked);
            var inner = Subqueries(masked);
            foreach (Match m in Path.Matches(masked))
            {
                if (flat[m.Index] != ' ' || !Same(m.Groups[1].Value, shape.Alias) || inner.Any(s => m.Index > s.Start && m.Index < s.End)) continue;
                edits.Add((m.Index, m.Groups[1].Length + 1, ""));
            }
            // NEXT_90_DAYS starts tomorrow, like NEXT_N_DAYS:90.
        foreach (Match m in Next90.Matches(masked)) edits.Add((m.Index, m.Length, "NEXT_N_DAYS:90"));
        soql = Apply(soql, edits);
            shape = Parse(soql);
        }

        // `SELECT Id FROM Product2 WHERE Product2.Name = 'x'` qualifies a field with its own object.
        if (target != null && soql.Contains(target + ".", StringComparison.OrdinalIgnoreCase) && FieldsOf(target) != null && Relationship(target, target) == null)
        {
            var masked = DataCompatRuntime.Mask(soql);
            var inner = Subqueries(masked);
            var edits = new List<(int, int, string)>();
            foreach (Match m in Path.Matches(masked))
            {
                if (!Same(m.Groups[1].Value, target) || (m.Index < shape.FromEnd && m.Index >= shape.FromEnd - shape.From.Length)) continue;
                if (inner.Any(s => m.Index > s.Start && m.Index < s.End)) continue;
                var next = m.Groups[2].Value.Split('.')[0];
                if (Field(target, next) == null && Relationship(target, next) == null) continue;
                edits.Add((m.Index, m.Groups[1].Length + 1, ""));
            }
            if (edits.Count > 0)
            {
                soql = Apply(soql, edits);
                shape = Parse(soql);
            }
        }

        var subs = Subqueries(DataCompatRuntime.Mask(soql));
        if (subs.Count > 0)
        {
            var edits = new List<(int, int, string)>();
            foreach (var (start, end) in subs)
            {
                var body = soql.Substring(start + 1, end - start - 1);
                var rewritten = Rewrite(body, target, end <= shape.FromEnd);
                if (rewritten != body) edits.Add((start + 1, end - start - 1, rewritten));
            }
            if (edits.Count > 0)
            {
                soql = Apply(soql, edits);
                shape = Parse(soql);
            }
        }

        if (shape.Has("ORDER BY") && (soql = PicklistNulls(soql, shape, target)) != shape.Text) shape = Parse(soql);
        if (!child && shape.Has("WHERE") && soql.Contains("false", StringComparison.OrdinalIgnoreCase))
            soql = UnsetFlags(soql, shape, target);

        if (!AnyFields.IsMatch(shape.Select) || FieldsOf(target) == null) return soql;
        var items = Split(shape.Select);
        var explicitNames = new HashSet<string>(items.Where(i => !FieldsCall.IsMatch(i)), StringComparer.OrdinalIgnoreCase);
        var output = new List<string>();
        var expanded = false;
        foreach (var item in items)
        {
            var call = FieldsCall.Match(item);
            if (!call.Success) { output.Add(item); continue; }
            expanded = true;
            var kind = call.Groups[1].Value.ToUpperInvariant();
            if (kind is not ("ALL" or "CUSTOM" or "STANDARD")) throw new QueryException("Invalid FIELDS() argument: " + call.Groups[1].Value);
            // Apex supports only FIELDS(STANDARD); the other forms are for API queries.
            if (kind != "STANDARD") throw new QueryException("The SOQL FIELDS function is not supported with an unbounded set of fields in this API.");
            foreach (var token in FieldsOf(target).Values)
            {
                var field = token.getDescribe();
                if (field.isCustom()) continue;
                if (explicitNames.Add(field.getName())) output.Add(field.getName());
            }
        }
        if (!expanded) return soql;
        if (output.Count == 0) output.Add("Id");
        return "SELECT " + string.Join(", ", output) + " FROM " + shape.From + soql.Substring(shape.FromEnd);
    }

    private static readonly Regex FalseFlag = new(@"(?<![\w.:])([A-Za-z_]\w*)\s*(=|!=|<>)\s*false\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Stored checkboxes are never null on the platform, so an unset standard flag matches false.
    private static string UnsetFlags(string soql, Shape shape, string target)
    {
        var masked = DataCompatRuntime.Mask(soql);
        var where = Regex.Match(masked.Substring(shape.FromEnd), @"\bWHERE\b", RegexOptions.IgnoreCase);
        if (!where.Success) return soql;
        var start = shape.FromEnd + where.Index;
        var end = start + where.Length + shape.Get("WHERE").Length + 2;
        var inner = Subqueries(masked);
        var edits = new List<(int, int, string)>();
        foreach (Match m in FalseFlag.Matches(masked, start))
        {
            if (m.Index > end || inner.Any(s => m.Index > s.Start && m.Index < s.End)) continue;
            var field = Field(target, m.Groups[1].Value);
            if (field == null || field.getType() != DisplayType.BOOLEAN || field.isCustom() || field.isCalculated() || field.getName() is "IsActive" or "IsDeleted") continue;
            edits.Add((m.Index, m.Length, m.Groups[1].Value + (m.Groups[2].Value == "=" ? " != true" : " = true")));
        }
        return Apply(soql, edits);
    }

    private static List<(int Start, int End)> Subqueries(string masked)
    {
        var found = new List<(int, int)>();
        for (var m = Subquery.Match(masked); m.Success;)
        {
            var end = Close(masked, m.Index);
            if (end < 0) break;
            found.Add((m.Index, end));
            m = Subquery.Match(masked, end);
        }
        return found;
    }

    public static void ValidateOffset(string soql)
    {
        if (soql == null || soql.IndexOf("offset", StringComparison.OrdinalIgnoreCase) < 0) return;
        var shape = Parse(soql);
        if (shape != null && long.TryParse(shape.Get("OFFSET")?.Trim(), out var offset) && offset > 2000)
            throw new QueryException($"Maximum SOQL offset allowed for apiName {shape.From} is 2000");
    }

    // Rejects custom fields that a described object does not have.
    public static void ValidateCustomFields(string soql)
    {
        if (soql == null || soql.IndexOf("__c", StringComparison.OrdinalIgnoreCase) < 0) return;
        var shape = Parse(soql);
        var fields = shape == null ? null : FieldsOf(shape.From);
        if (fields == null) return;
        var describe = SchemaCatalog.GetType(shape.From).getDescribe();
        // Objects known only from Apex source have no authoritative field list.
        if (describe.isCustom() && ObjectMetadata.For(describe.getName()) == null) return;
        foreach (var item in Split(shape.Select))
        {
            if (item.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(item, @"^[A-Za-z_]\w*$") && !fields.ContainsKey(item))
                throw new QueryException($"No such column '{item}' on entity '{describe.getName()}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.");
        }
    }

    // ---------- Values ----------

    internal static bool IsNumber(object v) => v is int or long or decimal or double or float or short or byte;

    internal static decimal Number(object v) => Convert.ToDecimal(v, CultureInfo.InvariantCulture);

    internal static string Key(object v) => v switch
    {
        null => "\u0000",
        ID id => "i" + id.to15().ToLowerInvariant(),
        string s => "s" + s.ToLowerInvariant(),
        Datetime t => "t" + t.getTime(),
        _ when IsNumber(v) => "n" + Number(v).ToString("0.############################", CultureInfo.InvariantCulture),
        _ => "o" + Convert.ToString(v, CultureInfo.InvariantCulture)
    };

    internal static int Compare(object a, object b)
    {
        if (a is Datetime && b is string sb && DateConst.Match(sb) is { Success: true } mb && mb.Length == sb.Length) b = ParseDate(sb);
        if (IsNumber(a) && IsNumber(b)) return Number(a).CompareTo(Number(b));
        if (a is Date da && b is Date db) return da.CompareTo(db);
        if (a is Date or Datetime && b is Date or Datetime) return Stamp(a).CompareTo(Stamp(b));
        if (a is Time ta && b is Time tb) return string.CompareOrdinal(ta.toString(), tb.toString());
        if (a is bool ba && b is bool bb) return ba.CompareTo(bb);
        if (a is ID ia && (b is ID || b is string)) return string.Compare(ia.to15(), ID.valueOf(b.ToString()).to15(), StringComparison.OrdinalIgnoreCase);
        return string.Compare(Convert.ToString(a, CultureInfo.InvariantCulture), Convert.ToString(b, CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
    }

    private static Datetime Stamp(object v) => v as Datetime ?? ((Date)v).toDatetime();
}
