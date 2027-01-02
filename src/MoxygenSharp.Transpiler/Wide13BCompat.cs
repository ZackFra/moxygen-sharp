using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide13BCompat
{
    private const string Args = @"\((?>[^()""]+|\((?<d>)|\)(?<-d>)|""(?:\\.|[^""\\])*"")*(?(d)(?!))\)";
    private const string Index = @"\[(?>[^\[\]""]+|\[(?<e>)|\](?<-e>)|""(?:\\.|[^""\\])*"")*(?(e)(?!))\]";
    private static readonly Regex Cast = new(@"(?<![\w>])\(Name\)\s*(?!(?:is|as|instanceof)\b)(?<v>@?\w+(?:" + Args + @"|" + Index + @"|\.@?\w+(?:" + Args + @")?)+)", RegexOptions.Compiled);

    // `(Name)t.What` casts the whole member chain.
    internal static string Casts(string code) =>
        code.Contains("(Name)") ? Cast.Replace(code, "ApexCast.To<Name>(${v})") : code;
}
