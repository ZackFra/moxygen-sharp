using System.Text.RegularExpressions;

namespace Apex.ApexSharp;

public static partial class Soql
{
    private sealed class W24MNullSet { }
    private static readonly W24MNullSet W24MNull = new();
    private static readonly Regex W24MIn = new(@"(?<![\w.:])(?<f>[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s+(?<not>NOT\s+)?IN\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex W24MOffset = new(@"\bOFFSET\s+(?:\d|:)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // The org reports inline COUNT() with OFFSET as the uncatchable ORDER BY error.
    private static void W24MCheckCount(string soql)
    {
        if (soql != null && soql.Contains("offset", StringComparison.OrdinalIgnoreCase) && W24MOffset.IsMatch(MaskLiterals(soql)))
            throw new Apex.System.UnexpectedException("COUNT() and ORDER BY may not be used together");
    }

    public static object W24MSetBind<T>(Apex.System.Set<T> set) => (object)set ?? W24MNull;

    // Inline SOQL treats a null Set as a list holding only null.
    private static string W24MNullFilter(string soql, Match bind)
    {
        var m = W24MIn.Match(MaskLiterals(soql.Substring(0, bind.Index)));
        if (!m.Success) return null;
        return soql.Substring(0, m.Index) + m.Groups["f"].Value + (m.Groups["not"].Success ? " != null" : " = null") + soql.Substring(bind.Index + bind.Length);
    }
}
