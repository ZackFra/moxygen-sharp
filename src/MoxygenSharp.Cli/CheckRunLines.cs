using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Cli;

// Maps generated C# lines in stack frames back to Apex lines inside the same method.
internal sealed class CheckRunLines
{
    private static readonly Regex Word = new(@"[A-Za-z_]\w{2,}", RegexOptions.Compiled);
    private static readonly Regex Literal = new(@"'(?:\\.|[^'\\\n])*'", RegexOptions.Compiled);
    private readonly Dictionary<string, string> sources;
    private readonly Dictionary<string, (string[] Apex, string[] Code, string[] Generated)> files = new();
    private readonly Dictionary<(string, int, string), int> cache = new();

    private CheckRunLines(Dictionary<string, string> sources) => this.sources = sources;

    public static void Save(string dll, IEnumerable<(string Generated, string Apex, string Text)> files)
    {
        var map = new Dictionary<string, string>();
        foreach (var (generated, apex, text) in files)
        {
            File.WriteAllText(generated + ".final", text);
            map[generated] = Path.GetFullPath(apex);
        }
        File.WriteAllText(dll + ".sources", JsonSerializer.Serialize(map));
    }

    public static void Load(string dll)
    {
        if (!File.Exists(dll + ".sources")) return;
        var lines = new CheckRunLines(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(dll + ".sources")));
        Apex.System.StackLines.Resolver = lines.Resolve;
        current = lines;
    }

    private static CheckRunLines current;

    /// <summary>The approximate Apex line of the innermost user frame.</summary>
    public static string Describe(Exception ex)
    {
        if (current == null) return null;
        try
        {
            foreach (var frame in new StackTrace(ex, true).GetFrames())
            {
                var line = current.Resolve(frame);
                if (line <= 0) continue;
                var path = frame.GetFileName();
                return $"{Path.GetFileName(current.sources[path])}:{line}: {current.files[path].Apex[line - 1].Trim()}";
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or IndexOutOfRangeException) { }
        return null;
    }

    private int Resolve(StackFrame frame)
    {
        var path = frame.GetFileName();
        var line = frame.GetFileLineNumber() - 1;
        if (path == null || line < 0 || !sources.TryGetValue(path, out var source)) return 0;
        var method = frame.GetMethod();
        var name = method == null ? "" : method.Name == ".ctor" ? method.DeclaringType?.Name ?? "" : method.Name;
        var lambda = Regex.Match(name, "^<([^>]+)>");
        if (lambda.Success) name = lambda.Groups[1].Value;
        if (cache.TryGetValue((path, line, name), out var hit)) return hit;
        if (!files.TryGetValue(path, out var file))
        {
            var apex = File.ReadAllText(source);
            files[path] = file = (apex.Split('\n'), Literal.Replace(CheckSourceMap.StripComments(apex), "''").Split('\n'), File.ReadAllText(path + ".final").Split('\n'));
        }
        return cache[(path, line, name)] = line < file.Generated.Length ? Map(file.Apex, file.Code, file.Generated, line, name) : 0;
    }

    private static HashSet<string> Words(string text) => Word.Matches(text).Select(m => m.Value.ToLowerInvariant()).ToHashSet();

    private static int Map(string[] apex, string[] code, string[] generated, int line, string name)
    {
        var words = Words(generated[line]);
        var best = -1;
        var bestScore = 0.0;
        var declaration = new Regex(@"(?<![.\w])" + Regex.Escape(name) + @"\s*\([^;]*$", RegexOptions.IgnoreCase);
        var start = line;
        while (start >= 0 && !declaration.IsMatch(generated[start])) start--;
        if (name.Length > 0 && start >= 0)
        {
            // Count statements so blank lines and brace placement do not shift the estimate.
            var offset = generated.Skip(start + 1).Take(line - start).Count(l => l.TrimEnd().EndsWith(';'));
            for (var i = 0; i < code.Length; i++)
            {
                var m = declaration.Match(code[i]);
                if (!m.Success || Regex.IsMatch(code[i][..m.Index], @"[=(.,]|\b(new|return|class)\b")) continue;
                var depth = 0;
                var opened = false;
                var seen = 0;
                for (var j = i; j < code.Length && j < i + 2000; j++)
                {
                    var text = code[j].TrimEnd();
                    if (j > i && text.EndsWith(';')) seen++;
                    if (j > i)
                    {
                        var overlap = Words(apex[j]).Count(words.Contains);
                        var score = overlap * 2.0 + 1.0 / (1 + Math.Abs(seen - offset)) + (text.EndsWith(';') ? 0.1 : 0);
                        if (score > bestScore) { bestScore = score; best = j; }
                    }
                    foreach (var c in text)
                    {
                        if (c == '{') { depth++; opened = true; }
                        else if (c == '}') depth--;
                    }
                    if (opened && depth <= 0) break;
                }
            }
        }
        if (best >= 0) return best + 1;
        return Math.Clamp((int)((double)line / Math.Max(1, generated.Length) * apex.Length) + 1, 1, Math.Max(1, apex.Length));
    }
}
