using System.Text.RegularExpressions;
using Apex.System;

namespace Apex.ApexSharp;

public static partial class Sosl
{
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

public static partial class Search
{
    public static Apex.System.List<Apex.System.List<SObject>> query(string sosl) => Sosl.find(Sosl.Checked(sosl));
}
