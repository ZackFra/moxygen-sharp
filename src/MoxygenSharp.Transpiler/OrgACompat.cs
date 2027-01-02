using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class OrgACompat
{
    private static readonly Regex IndexedGet = new(@"\G\s*(?:\??\.\s*(?:size|isEmpty)\s*\(\s*\)|(?:\[\s*\d+\s*\]|\.\s*get\s*\(\s*\d+\s*\))\s*\??\.\s*get\s*\()", RegexOptions.Compiled);

    // [SELECT Name n FROM Account GROUP BY Name][0].get('n') reads an aggregate row.
    public static bool ReadsAggregate(string masked, int after) => IndexedGet.IsMatch(masked, after);
}
