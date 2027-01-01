using System.Text.RegularExpressions;
using Apex.System;

namespace Apex.ApexSharp;

public static class Sosl
{
    private static readonly Regex FindTerm = new(@"FIND\s+(?:'([^']*)'|:([A-Za-z_][\w\.]*))", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex InClause = new(@"\bIN\s+(ALL|NAME|EMAIL|PHONE)\s+FIELDS\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Returning = new(@"RETURNING\s+(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.Singleline);
    private static readonly Regex ObjectClause = new(@"([A-Za-z_][\w]*)\s*(?:\(([^)]*)\))?", RegexOptions.Compiled);

    public static Apex.System.List<Apex.System.List<SObject>> find(string sosl, params object[] parameters)
    {
        Limits.recordSosl();
        if (Test.FixedSearchResults != null)
        {
            return FixedResults(sosl);
        }

        var term = ResolveTerm(sosl, parameters);
        var scope = InClause.Match(sosl ?? string.Empty).Groups[1].Value.ToUpperInvariant();
        if (string.IsNullOrEmpty(scope))
        {
            scope = "ALL";
        }

        var results = new Apex.System.List<Apex.System.List<SObject>>();
        var returning = Returning.Match(sosl ?? string.Empty);
        if (!returning.Success)
        {
            return results;
        }

        foreach (var clause in SplitReturning(returning.Groups[1].Value))
        {
            var parsed = ObjectClause.Match(clause.Trim());
            if (!parsed.Success)
            {
                continue;
            }

            var objectName = parsed.Groups[1].Value;
            var fields = parsed.Groups[2].Success && !string.IsNullOrWhiteSpace(parsed.Groups[2].Value)
                ? parsed.Groups[2].Value
                : "Id, Name";
            var rows = Database.query("SELECT " + fields + " FROM " + objectName);
            var matched = new Apex.System.List<SObject>();
            foreach (var row in rows)
            {
                if (Matches(row, term, scope))
                {
                    matched.add(row);
                }
            }

            results.add(matched);
        }

        return results;
    }

    private static Apex.System.List<Apex.System.List<SObject>> FixedResults(string sosl)
    {
        var results = new Apex.System.List<Apex.System.List<SObject>>();
        var returning = Returning.Match(sosl ?? string.Empty);
        if (!returning.Success)
        {
            return results;
        }

        foreach (var clause in SplitReturning(returning.Groups[1].Value))
        {
            var parsed = ObjectClause.Match(clause.Trim());
            var matched = new Apex.System.List<SObject>();
            if (parsed.Success)
            {
                var objectName = parsed.Groups[1].Value;
                foreach (var id in Test.FixedSearchResults)
                {
                    var row = LocalDatabase.GetById(id);
                    if (row != null && string.Equals(row.ApiName, objectName, StringComparison.OrdinalIgnoreCase))
                    {
                        matched.add(row);
                    }
                }
            }

            results.add(matched);
        }

        return results;
    }

    private static Apex.System.List<string> SplitReturning(string returning)
    {
        var clauses = new Apex.System.List<string>();
        var depth = 0;
        var start = 0;
        for (var i = 0; i < returning.Length; i++)
        {
            if (returning[i] == '(') depth++;
            else if (returning[i] == ')') depth--;
            else if (returning[i] == ',' && depth == 0)
            {
                clauses.add(returning.Substring(start, i - start));
                start = i + 1;
            }
        }

        clauses.add(returning.Substring(start));
        return clauses;
    }

    private static string ResolveTerm(string sosl, object[] parameters)
    {
        var match = FindTerm.Match(sosl ?? string.Empty);
        if (!match.Success)
        {
            return string.Empty;
        }

        if (match.Groups[1].Success)
        {
            return match.Groups[1].Value;
        }

        return parameters != null && parameters.Length > 0 ? Convert.ToString(parameters[0]) : string.Empty;
    }

    private static bool Matches(SObject row, string term, string scope)
    {
        if (row == null || string.IsNullOrEmpty(term))
        {
            return false;
        }

        foreach (var pair in row.getPopulatedFieldsAsMap())
        {
            var field = pair.Key ?? string.Empty;
            if (scope == "NAME" && !field.Equals("Name", StringComparison.OrdinalIgnoreCase) && !field.Equals("FirstName", StringComparison.OrdinalIgnoreCase) && !field.Equals("LastName", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (scope == "EMAIL" && field.IndexOf("Email", StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            if (scope == "PHONE" && field.IndexOf("Phone", StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }

            var value = Convert.ToString(pair.Value);
            if (!string.IsNullOrEmpty(value) && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }
}

public static class Search
{
    public static Apex.System.List<Apex.System.List<SObject>> query(string sosl) => Sosl.find(sosl);
}
