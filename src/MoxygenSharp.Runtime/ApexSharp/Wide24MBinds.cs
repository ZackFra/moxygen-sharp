using System.Text.RegularExpressions;

namespace Apex.ApexSharp;

public static partial class Soql
{
    private sealed class W24MNullSet { }
    private static readonly W24MNullSet W24MNull = new();
    private static readonly Regex W24MIn = new(@"(?<![\w.:])(?<f>[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s+(?<not>NOT\s+)?IN\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static object W24MSetBind<T>(Apex.System.Set<T> set) => (object)set ?? W24MNull;

    // Inline SOQL treats a null Set as a list holding only null.
    private static string W24MNullFilter(string soql, Match bind)
    {
        var m = W24MIn.Match(MaskLiterals(soql.Substring(0, bind.Index)));
        if (!m.Success) return null;
        return soql.Substring(0, m.Index) + m.Groups["f"].Value + (m.Groups["not"].Success ? " != null" : " = null") + soql.Substring(bind.Index + bind.Length);
    }
}
