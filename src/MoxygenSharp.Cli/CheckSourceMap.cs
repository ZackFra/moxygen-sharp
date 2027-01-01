using System.Text.RegularExpressions;

namespace MoxygenSharp.Cli;

/// <summary>
/// The transpiler emits no line mapping, so this estimates the Apex line for a generated C#
/// line by matching identifiers near the proportional position in the source.
/// </summary>
internal sealed class CheckSourceMap
{
    private static readonly Regex Word = new(@"[A-Za-z_]\w*", RegexOptions.Compiled);
    private static readonly HashSet<string> Noise = new()
    {
        "public", "private", "protected", "global", "static", "final", "readonly", "new", "return", "this", "if", "else",
        "for", "foreach", "in", "while", "void", "null", "true", "false", "string", "integer", "int", "boolean", "bool",
        "apex", "system", "soql", "query", "queryone", "apexequals", "eq", "neq", "list", "map", "set", "id", "class",
        "override", "virtual", "object", "var", "typeof", "get", "select", "from", "where"
    };

    public string[] Apex { get; }
    public string[] Generated { get; }
    private readonly HashSet<string>[] apexWords;
    private readonly Dictionary<string, int> frequency = new();
    private readonly int generatedStart;

    public CheckSourceMap(string apex, string generated)
    {
        Apex = apex.Split('\n');
        Generated = generated.Split('\n');
        apexWords = StripComments(apex).Split('\n').Select(Words).ToArray();
        foreach (var set in apexWords)
            foreach (var w in set) frequency[w] = frequency.GetValueOrDefault(w) + 1;
        generatedStart = Math.Max(0, Array.FindIndex(Generated, l => Regex.IsMatch(l, @"\b(class|interface|enum)\s+\w")));
    }

    internal static string StripComments(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '\'')
            {
                for (i++; i < chars.Length && chars[i] != '\'' && chars[i] != '\n'; i++) if (chars[i] == '\\') i++;
            }
            else if (chars[i] == '/' && i + 1 < chars.Length && chars[i + 1] == '/')
            {
                for (; i < chars.Length && chars[i] != '\n'; i++) chars[i] = ' ';
            }
            else if (chars[i] == '/' && i + 1 < chars.Length && chars[i + 1] == '*')
            {
                var end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                end = end < 0 ? chars.Length - 1 : end + 1;
                for (; i <= end; i++) if (chars[i] != '\n') chars[i] = ' ';
                i--;
            }
        }
        return new string(chars);
    }

    private static HashSet<string> Words(string line)
    {
        var set = new HashSet<string>();
        foreach (Match m in Word.Matches(line))
        {
            var w = m.Value.ToLowerInvariant();
            if (w.Length > 1 && !Noise.Contains(w)) set.Add(w);
        }
        return set;
    }

    /// <summary>Returns a 1-based Apex line, or 0 when nothing matches.</summary>
    public int Map(int generatedLine, string hint)
    {
        if (generatedLine < 0 || generatedLine >= Generated.Length) return 0;
        var words = Words(Generated[generatedLine]);
        var focus = hint?.ToLowerInvariant();
        if (focus != null && frequency.ContainsKey(focus)) words.Add(focus);
        if (!words.Any(frequency.ContainsKey))
        {
            for (var i = generatedLine + 1; i < Math.Min(Generated.Length, generatedLine + 6) && words.Count == 0; i++) words = Words(Generated[i]);
            if (!words.Any(frequency.ContainsKey))
                for (var i = generatedLine - 1; i >= Math.Max(0, generatedLine - 8) && !words.Any(frequency.ContainsKey); i--) words = Words(Generated[i]);
        }

        var expected = (double)Math.Max(0, generatedLine - generatedStart) / Math.Max(1, Generated.Length - generatedStart) * Apex.Length;
        var best = -1;
        var bestScore = 0.0;
        for (var i = 0; i < apexWords.Length; i++)
        {
            var score = 0.0;
            foreach (var w in words)
                if (apexWords[i].Contains(w)) score += 1.0 / Math.Sqrt(frequency[w]) + (w == focus ? 0.5 : 0);
            if (score == 0) continue;
            if (hint != null && Regex.IsMatch(Apex[i], @"\b" + Regex.Escape(hint) + @"\b")) score += 0.5;
            score -= 0.3 * Math.Abs(i - expected) / Math.Max(1, Apex.Length);
            score += 0.3;
            if (score > bestScore) { bestScore = score; best = i; }
        }
        return best + 1;
    }
}
