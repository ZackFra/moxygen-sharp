using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

// DISTANCE(field, GEOLOCATION(lat, lon), unit) in WHERE and ORDER BY.
public static class SoqlDistance
{
    private const string Arg = @"(?::\s*\w+|-?[\d.]+(?:[eE][-+]?\d+)?)";
    private const string Call = @"DISTANCE\s*\(\s*(?<f>[\w.]+)\s*,\s*GEOLOCATION\s*\(\s*(?<lat>" + Arg + @")\s*,\s*(?<lon>" + Arg + @")\s*\)\s*,\s*'(?<u>\w+)'\s*\)";
    private static readonly Regex Filter = new(Call + @"\s*(?<op><=|>=|<|>)\s*(?<v>" + Arg + ")", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Order = new(@"^\s*" + Call + @"\s*(?<d>ASC|DESC)?\s*(?:NULLS\s+(?:FIRST|LAST))?\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static bool Mentions(string soql) => soql != null && soql.IndexOf("DISTANCE", StringComparison.OrdinalIgnoreCase) >= 0 && soql.IndexOf("GEOLOCATION", StringComparison.OrdinalIgnoreCase) >= 0;

    private static double Number(string text, Map<string, object> binds)
    {
        text = text.Trim();
        if (!text.StartsWith(':')) return double.Parse(text, CultureInfo.InvariantCulture);
        SoqlCompat.TryBind(binds, text.Substring(1).Trim(), out var v);
        v = ApexBoxing.Unbox(v) ?? throw new QueryException("Invalid bind expression type of ANY for column of type Double");
        return Convert.ToDouble(v, CultureInfo.InvariantCulture);
    }

    private static Func<SObject, double?> Measure(Match m, Map<string, object> binds)
    {
        var field = m.Groups["f"].Value;
        string lat, lon;
        if (field.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) { var s = field[..^3]; lat = s + "__Latitude__s"; lon = s + "__Longitude__s"; }
        else { var s = field.EndsWith("Address", StringComparison.OrdinalIgnoreCase) ? field[..^7] : field; lat = s + "Latitude"; lon = s + "Longitude"; }
        var origin = new Location(Number(m.Groups["lat"].Value, binds), Number(m.Groups["lon"].Value, binds));
        var unit = m.Groups["u"].Value;
        return row =>
        {
            var a = ApexBoxing.Unbox(SoqlCompat.Read(row, lat));
            var b = ApexBoxing.Unbox(SoqlCompat.Read(row, lon));
            if (a == null || b == null) return null;
            return Location.getDistance(origin, new Location(Convert.ToDouble(a, CultureInfo.InvariantCulture), Convert.ToDouble(b, CultureInfo.InvariantCulture)), unit);
        };
    }

    public static string Rewrite(string soql, Map<string, object> binds)
    {
        if (!Mentions(soql)) return soql;
        var shape = SoqlCompat.Parse(soql);
        if (shape == null || !SchemaCatalog.Contains(shape.From)) return soql;
        var edits = new List<(int, int, string)>();
        foreach (Match m in Filter.Matches(soql))
        {
            var measure = Measure(m, binds);
            var limit = Number(m.Groups["v"].Value, binds);
            var op = m.Groups["op"].Value;
            var ids = new List<ID>();
            foreach (var row in LocalDatabase.AllHandler?.Invoke(shape.From) ?? Enumerable.Empty<SObject>())
            {
                if (row == null || measure(row) is not { } d) continue;
                if (op switch { "<" => d < limit, "<=" => d <= limit, ">" => d > limit, _ => d >= limit }) ids.Add(row.Id);
            }
            var name = "mxgeo" + edits.Count;
            binds[name] = ids;
            edits.Add((m.Index, m.Length, "Id IN :" + name));
        }
        return SoqlCompat.Apply(soql, edits);
    }

    public static List<SObject> Run(string soql, Map<string, object> binds, Func<string, Map<string, object>, List<SObject>> query)
    {
        if (!Mentions(soql)) return query(soql, binds);
        var shape = SoqlCompat.Parse(soql);
        var order = shape?.Get("ORDER BY");
        var m = order == null ? null : Order.Match(order);
        if (m == null || !m.Success) return query(soql, binds);
        var measure = Measure(m, binds);
        var plain = "SELECT " + shape.Select + " FROM " + shape.From;
        foreach (var (name, body) in shape.Clauses)
            if (name is not ("ORDER BY" or "LIMIT" or "OFFSET")) plain += " " + name + " " + body;
        var rows = query(plain, binds) ?? new List<SObject>();
        Func<SObject, double> key = r => measure(SoqlCompat.Stored(r.Id) ?? r) ?? double.MaxValue;
        IEnumerable<SObject> sorted = SoqlCompat.Same(m.Groups["d"].Value, "DESC") ? rows.OrderByDescending(key) : rows.OrderBy(key);
        if (SoqlCompat.Count(shape.Get("OFFSET"), binds) is { } skip) sorted = sorted.Skip(skip);
        if (SoqlCompat.Count(shape.Get("LIMIT"), binds) is { } take) sorted = sorted.Take(take);
        return new List<SObject>(sorted);
    }
}
