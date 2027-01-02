using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

// Evaluates aliased FORMAT() and toLabel() in the select list of record queries.
public static partial class SoqlFormat
{
    private static readonly Regex Call = new(@"^(?<fn>FORMAT|TOLABEL)\s*\(\s*(?<path>[A-Za-z_][\w.]*)\s*\)\s*(?<alias>[A-Za-z_]\w*)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly CultureInfo Us = CultureInfo.GetCultureInfo("en-US");

    private static bool Handles(string item)
    {
        var m = Call.Match(item);
        return m.Success && (m.Groups["alias"].Success || (SoqlCompat.Same(m.Groups["fn"].Value, "format") || SoqlCompat.Same(m.Groups["fn"].Value, "tolabel") && !m.Groups["path"].Value.Contains('.')));
    }

    internal static bool KeepsAliased(string soql)
    {
        var shape = SoqlCompat.Parse(soql);
        return shape != null && !shape.Has("GROUP BY") && SoqlCompat.FieldsOf(shape.From) != null
            && SoqlCompat.Split(shape.Select).Any(i => Handles(i) && Call.Match(i).Groups["alias"].Success);
    }

    public static List<SObject> Run(string soql, Map<string, object> binds, Func<string, Map<string, object>, List<SObject>> query)
    {
        if (soql == null || (soql.IndexOf("format", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("tolabel", StringComparison.OrdinalIgnoreCase) < 0)) return query(soql, binds);
        var shape = SoqlCompat.Parse(soql);
        if (shape == null || shape.Has("GROUP BY") || SoqlCompat.FieldsOf(shape.From) == null) return query(soql, binds);
        var items = SoqlCompat.Split(shape.Select);
        var select = new List<string>(items.Where(i => !Handles(i)));
        if (select.Count == items.Count) return query(soql, binds);

        var calls = new List<(string Path, string Target, bool Label, bool Inline)>();
        foreach (var item in items.Where(Handles))
        {
            var m = Call.Match(item);
            var path = m.Groups["path"].Value;
            var target = m.Groups["alias"].Success ? m.Groups["alias"].Value : SoqlCompat.Field(shape.From, path)?.getName() ?? path;
            calls.Add((path, target, SoqlCompat.Same(m.Groups["fn"].Value, "tolabel"), !m.Groups["alias"].Success && SoqlCompat.Same(m.Groups["fn"].Value, "format")));
            if (!select.Contains(path, StringComparer.OrdinalIgnoreCase)) select.Add(path);
        }

        var rows = query("SELECT " + string.Join(", ", select) + " FROM " + shape.From + soql.Substring(shape.FromEnd), binds);
        if (rows == null) return null;
        foreach (var row in rows)
        {
            var stored = SoqlCompat.Stored(row.Id) ?? row;
            var values = calls.Select(c => c.Label ? Label(SoqlCompat.Describe(shape.From, c.Path, out _), SoqlCompat.Read(stored, c.Path)) : Format(SoqlCompat.Read(stored, c.Path))).ToList();
            for (var i = 0; i < calls.Count; i++) if (calls[i].Inline) row.PutFormatted(calls[i].Target, values[i]); else { row.PutInternal(calls[i].Target, values[i]); if (values[i] == null && calls[i].Label && !SoqlCompat.Same(calls[i].Target, calls[i].Path)) Wide12BColumns.Hide(ref row.Columns, calls[i].Target); }
        }
        return rows;
    }

    private static object Label(DescribeFieldResult field, object value)
    {
        if (field == null || value is not string text) return value;
        var entries = field.getPicklistValues();
        return string.Join(";", text.Split(';').Select(v => entries.FirstOrDefault(e => SoqlCompat.Same(e.getValue(), v))?.getLabel() ?? v));
    }

    private static object Format(object value) => value switch
    {
        null => null,
        Date d => OrgCCompat.DateText(d),
        Datetime t => Wide14MCompat.DatetimeText(t),
        _ when SoqlCompat.IsNumber(value) => SoqlCompat.Number(value).ToString("#,##0.##########", Us),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };
}
