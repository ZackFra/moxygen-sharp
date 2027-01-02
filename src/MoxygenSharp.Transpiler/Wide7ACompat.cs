using System.Globalization;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// From API 67.0 on, Apex runs SOQL and DML in user mode unless the code asks for system mode.
internal static class Wide7ACompat
{
    private const string Marker = "moxygenSystemModeDml";
    private const string Facade = "global::Apex.System.UserModeDatabase.";
    private static readonly Regex Version = new(@"<apiVersion>\s*([\d.]+)\s*</apiVersion>", RegexOptions.Compiled);
    private static readonly Regex Marked = new(Marker + @"\s*\(\s*\)\s*;\s*(?:\{\s*)?Soql\.(insert|update|upsert|delete|undelete|merge)\(", RegexOptions.Compiled);
    private static readonly Regex Call = new(@"(?<![\w.:])(?:global::Apex\.System\.)?(?<owner>Soql|Database)\.(?<fn>\w+)(?<type><[\w.:]+>)?\(", RegexOptions.Compiled);
    private static readonly Regex Dml = new("^(insert|update|upsert|delete|undelete|merge)$", RegexOptions.Compiled);
    private static readonly Regex Inline = new("^(query|queryOne|queryOneOrNull|queryAggregate|queryAggregateOne|queryAggregateOneOrNull|aggregates|countQuery|queryLocator)$", RegexOptions.Compiled);
    private static readonly Regex Dynamic = new("^dynamic(Query|Count|Locator)$", RegexOptions.Compiled);

    [ThreadStatic] private static bool active;
    private static readonly SortedSet<string> Modern = new(StringComparer.OrdinalIgnoreCase);

    public static void Begin()
    {
        active = false;
        Modern.Clear();
    }

    public static void Enter(string file, string ns)
    {
        active = false;
        if (ns == "Moxygen") return;
        var meta = file + "-meta.xml";
        if (!File.Exists(meta)) return;
        var m = Version.Match(File.ReadAllText(meta));
        if (!m.Success || !double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var version) || version < 67) return;
        active = true;
        Modern.Add(Path.GetFileNameWithoutExtension(file));
    }

    public static void Leave() => active = false;

    public static string SystemDml(string verb) => active ? "{ " + Marker + "(); " + verb + " " : null;

    public static void Apply(IEnumerable<TranspileResult> results)
    {
        if (Modern.Count == 0) return;
        foreach (var result in results)
        {
            if (!result.Success || !result.SourcePath.EndsWith(".cls", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Modern.Contains(Path.GetFileNameWithoutExtension(result.SourcePath)) || !File.Exists(result.OutputPath)) continue;
            var code = File.ReadAllText(result.OutputPath);
            var rewritten = Rewrite(code);
            if (rewritten != code) File.WriteAllText(result.OutputPath, rewritten);
        }
    }

    private static string Rewrite(string code)
    {
        code = Marked.Replace(code, m => m.Value.Substring(m.Value.IndexOf(';') + 1, m.Groups[1].Index - m.Index - m.Value.IndexOf(';') - 1) + m.Groups[1].Value + "AsSystem(");
        code = Regex.Replace(code, Marker + @"\s*\(\s*\)\s*;", "");
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Call.Matches(masked))
        {
            var fn = m.Groups["fn"].Value;
            var open = m.Index + m.Length - 1;
            var soql = m.Groups["owner"].Value == "Soql";
            if (soql && Dml.IsMatch(fn))
            {
                edits.Add((m.Index, m.Length, "Soql." + fn + "AsUser" + m.Groups["type"].Value + "("));
                continue;
            }

            var inline = soql && Inline.IsMatch(fn);
            var dynamic = soql && Dynamic.IsMatch(fn);
            var database = !soql && fn is "insert" or "update" or "upsert" or "delete" or "undelete" or "query" or "countQuery" or "getQueryLocator";
            if (!inline && !dynamic && !database) continue;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var args = SourceScanner.SplitArgs(code.Substring(open + 1, close - open - 1), true);
            if (args[0].Length == 0) continue;
            if (database)
            {
                edits.Add((m.Index, m.Length, Facade + fn + "("));
                continue;
            }

            if (fn == "queryLocator" && !(args[0].StartsWith('"') || args[0].StartsWith("@\""))) continue;
            if (dynamic && (args.Count < 2 || !(args[1] is "this" or "null" || args[1].StartsWith("typeof(")))) continue;
            edits.Add((open + 1, 0, "global::Apex.System.Wide7ACompat.UserQuery("));
            edits.Add((FirstComma(masked, open + 1, close), 0, ")"));
        }

        return SourceScanner.Apply(code, edits);
    }

    private static int FirstComma(string masked, int start, int close)
    {
        for (var i = start; i < close; i++)
        {
            if (masked[i] is '(' or '[' or '{')
            {
                i = SourceScanner.FindClose(masked, i);
                if (i < 0) return close;
            }
            else if (masked[i] == ',') return i;
        }

        return close;
    }
}
