using System.Collections;
using System.Text.RegularExpressions;

namespace Apex.System;

// Bind values in dynamic SOQL must have the type of the column they are compared with.
internal static partial class Wide16BSoql
{
    private static readonly Regex BoundFilter = new(@"(?<![\w.:$])(?:(?<fn>" + DateFns + @")\s*\(\s*[A-Za-z_][\w.]*\s*\)|(?<f>[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*))\s*(?<op><=|>=|!=|<>|=|<|>|\s(?:NOT\s+)?(?:LIKE|IN)\b)\s*:\s*(?<b>\w+)(?![\w.(])", I);
    private static readonly Regex BoundLimit = new(@"^:\s*(\w+)$", RegexOptions.Compiled);

    private static void CheckBindTypes(string soql, Map<string, object> binds)
    {
        if (binds.size() == 0) return;
        try { CheckBindTypes(ProjectNamespace.LocalQuery(soql.Trim()), null, false, binds); }
        catch (global::System.Exception e) when (e is not QueryException) { }
    }

    private static void CheckBindTypes(string soql, string parent, bool child, Map<string, object> binds)
    {
        var shape = SoqlCompat.Parse(soql);
        if (shape == null || shape.Alias != null || !Name.IsMatch(shape.From)) return;
        var from = child ? SoqlCompat.Child(parent, shape.From)?.getChildSObject().ToString() : shape.From;
        if (from == null || Known(from) is not { } target) return;
        var masked = DataCompatRuntime.Mask(soql);
        var outer = masked.ToCharArray();
        for (var s = Inner.Match(masked); s.Success; )
        {
            var end = SoqlCompat.Close(masked, s.Index);
            if (end < 0) return;
            CheckBindTypes(soql.Substring(s.Index + 1, end - s.Index - 1), target, end < shape.FromEnd, binds);
            Array.Fill(outer, ' ', s.Index, end - s.Index + 1);
            s = Inner.Match(masked, end);
        }
        if (shape.Get("LIMIT") is { } limit && BoundLimit.Match(limit) is { Success: true } l && SoqlCompat.TryBind(binds, l.Groups[1].Value, out var n)
            && ApexBoxing.Unbox(n) is string or bool or Date or Datetime or ID)
            throw new QueryException("Limit expression must be of type Integer");
        if (shape.Get("WHERE") is not { } where) return;
        var at = Regex.Match(SoqlCompat.Flat(masked).Substring(shape.FromEnd), @"\bWHERE\s*", RegexOptions.IgnoreCase);
        var start = shape.FromEnd + at.Index + at.Length;
        var body = new string(outer, start, global::System.Math.Min(where.Length, outer.Length - start));
        foreach (Match m in BoundFilter.Matches(body))
        {
            if (!SoqlCompat.TryBind(binds, m.Groups["b"].Value, out var bound) || bound == null) continue;
            var op = m.Groups["op"].Value.Trim().ToUpperInvariant();
            var many = op.EndsWith("IN");
            string column;
            if (m.Groups["fn"].Success) column = SoqlCompat.Same(m.Groups["fn"].Value, "DAY_ONLY") ? "Date" : "Integer";
            else column = ColumnType(target, m.Groups["f"].Value);
            if (column == null) continue;
            if (bound is IDictionary)
            {
                if (many) throw new QueryException("IN operator must be used with an iterable expression");
                continue;
            }
            var given = BindType(bound, out var record);
            if (given == null) continue;
            if (record && column == "Id" && (many || bound is IEnumerable)) continue;
            if (!Fits(given, column) && !(column == "Integer" && ApexBoxing.Unbox(bound) is decimal whole && whole == decimal.Truncate(whole))) throw new QueryException($"Invalid bind expression type of {given} for column of type {column}");
        }
    }

    private static string ColumnType(string target, string path)
    {
        var parts = path.Split('.');
        for (var i = 0; i < parts.Length - 1; i++)
        {
            var refs = SoqlCompat.Relationship(target, parts[i])?.getReferenceTo();
            if (refs is not { Count: 1 } || Known(refs[0].ToString()) is not { } next) return null;
            target = next;
        }
        var name = parts[^1];
        if (Describe(target, name) is { } f)
        {
            if (f.Long) throw new QueryException($"field '{f.Name}' can not be filtered in a query call");
            return f.Type switch { "string" => "String", "integer" => "Integer", "double" => "Decimal", "boolean" => "Boolean", "date" => "Date", "dateTime" => "Datetime", _ => null };
        }
        return OrgACompat.Find(target, name) is { Type: "id" or "reference" } && SoqlCompat.Field(target, name) != null ? "Id" : null;
    }

    private static string TypeName(global::System.Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        t = ApexBoxing.Underlying(t) ?? t;
        if (t == typeof(string)) return "String";
        if (t == typeof(int)) return "Integer";
        if (t == typeof(long)) return "Long";
        if (t == typeof(decimal)) return "Decimal";
        if (t == typeof(double)) return "Double";
        if (t == typeof(bool)) return "Boolean";
        if (t == typeof(Date)) return "Date";
        if (t == typeof(Datetime)) return "Datetime";
        if (t == typeof(Time)) return "Time";
        if (t == typeof(ID)) return "Id";
        return null;
    }

    private static string BindType(object bound, out bool record)
    {
        bound = ApexBoxing.Unbox(bound);
        record = bound is SObject;
        if (bound is SObject one) return one.ApiName is null or "SObject" or "AggregateResult" ? null : one.ApiName;
        if (bound is string || bound is not IEnumerable items) return TypeName(bound.GetType());
        var type = bound.GetType();
        if (!type.IsGenericType || bound is not IApexCollection) return null;
        var item = type.GetGenericArguments()[0];
        if (TypeName(item) is { } declared) return declared;
        if (bound is List<object> { Declared: true } or Set<object> && ReferenceEquals(Wide10ACompat.Original(bound), bound)) return "ANY";
        foreach (var x in items)
        {
            var v = ApexBoxing.Unbox(x);
            if (v == null) continue;
            if (v is SObject s) { record = true; return s.ApiName is null or "SObject" or "AggregateResult" ? null : s.ApiName; }
            return TypeName(v.GetType());
        }
        return W23BDeclaredType(bound);
    }

    private static bool Fits(string given, string column) => column switch
    {
        "String" or "Id" => given is "String" or "Id",
        "Integer" => given == "Integer",
        "Decimal" => given is "Integer" or "Long" or "Decimal" or "Double",
        "Datetime" => given is "Datetime" or "Date",
        _ => given == column,
    };
}

public partial class Address
{
    // Inside the text of a record or a map, an address prints as a bare list of its parts.
    internal string Listed()
    {
        var at = base.ToJson();
        return "API address [ " + string.Join(", ", new[] { streetValue, cityValue, stateValue, postalValue, countryValue, stateCodeValue, countryCodeValue,
            Coord((double?)at["latitude"]), Coord((double?)at["longitude"]), accuracyValue }.Select(p => p ?? "null")) + "]";
    }
}

public static partial class SoqlCompat
{
    private static readonly Regex InList = new(@"(?<![\w.:$])(?<f>[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s+(?<not>NOT\s+)?IN\s*\((?<v>(?:' *'|[^()'])*)\)", I);
    private static readonly Regex InItem = new(@"^(?:' *'|-?\d+(?:\.\d+)?)$", RegexOptions.Compiled);

    // The engine mishandles null and date literals inside IN lists, so those become comparisons.
    internal static string PrepareInLists(string soql)
    {
        if (soql.IndexOf('(') < 0 || soql.IndexOf("in", StringComparison.OrdinalIgnoreCase) < 0) return soql;
        var masked = DataCompatRuntime.Mask(soql);
        List<(int, int, string)> edits = null;
        foreach (Match m in InList.Matches(masked))
        {
            var field = m.Groups["f"].Value;
            if (Same(field, "NOT") || Same(field, "AND") || Same(field, "OR")) continue;
            var g = m.Groups["v"];
            var shape = g.Value.Split(',').Select(s => s.Trim()).ToArray();
            var items = soql.Substring(g.Index, g.Length);
            var empty = false;
            var dated = false;
            var ok = true;
            var raw = Split(items);
            if (raw.Count != shape.Length) continue;
            var rest = new List<string>();
            for (var i = 0; i < shape.Length; i++)
            {
                var s = shape[i];
                if (Same(s, "null") || raw[i] == "''") { empty = true; continue; }
                if (DateConst.Match(s) is { Success: true } d && d.Length == s.Length) dated = true;
                else if (!InItem.IsMatch(s)) { ok = false; break; }
                rest.Add(raw[i]);
            }
            if (!ok || !empty && !dated) continue;
            var negate = m.Groups["not"].Success;
            var terms = new List<string>();
            if (empty) terms.Add(field + (negate ? " != null" : " = null"));
            if (dated) foreach (var v in rest) terms.Add(field + (negate ? " != " : " = ") + v);
            else if (rest.Count > 0) terms.Add(field + (negate ? " NOT IN (" : " IN (") + string.Join(", ", rest) + ")");
            (edits ??= new()).Add((m.Index, m.Length, terms.Count == 1 ? terms[0] : "(" + string.Join(negate ? " AND " : " OR ", terms) + ")"));
        }
        return edits == null ? soql : Apply(soql, edits);
    }
}
