using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace MoxygenSharp.Cli;

/// <summary>
/// Removes the smallest region around each C# syntax error that lets the rest of a generated
/// file parse, so the file's declarations and other bodies still take part in semantic analysis.
/// Line numbers are preserved. Falls back to excluding the file when no region works.
/// </summary>
internal sealed class CheckSyntaxRepair
{
    public sealed record Region(int Start, int End, Diagnostic Error, string Text);

    private const int MaxRegions = 200;
    private static readonly Regex TypeHeader = new(@"\b(class|interface|enum|struct|namespace)\s+[\w.]", RegexOptions.Compiled);
    private static readonly Regex Continuation = new(@"^(else|catch|finally)\b", RegexOptions.Compiled);
    private static readonly Regex Control = new(@"^(if|else|for|foreach|while|do|switch|try|using)\b", RegexOptions.Compiled);

    public List<Region> Regions { get; } = new();
    public HashSet<string> RemovedNames { get; } = new(StringComparer.Ordinal);
    public SyntaxTree Tree { get; private set; }

    public static CheckSyntaxRepair Repair(string path, string text, CSharpParseOptions options)
    {
        var repair = new CheckSyntaxRepair();
        var lines = text.Split('\n');
        var tree = CSharpSyntaxTree.ParseText(text, options, path);
        while (true)
        {
            var errors = Errors(tree);
            if (errors.Count == 0)
            {
                repair.Tree = tree;
                return repair;
            }

            var error = errors[0];
            var line = LineOf(error);
            Region accepted = null;
            if (repair.Regions.Count < MaxRegions)
            {
                foreach (var (start, end, replacement) in Candidates(lines, line))
                {
                    var copy = (string[])lines.Clone();
                    for (var i = start; i <= end; i++) copy[i] = "";
                    copy[start] = replacement;
                    var next = CSharpSyntaxTree.ParseText(string.Join('\n', copy), options, path);
                    var remaining = Errors(next);
                    if (remaining.Count > 0 && LineOf(remaining[0]) <= end) continue;
                    accepted = new Region(start, end, error, string.Join('\n', lines[start..(end + 1)]));
                    lines = copy;
                    tree = next;
                    break;
                }
            }

            if (accepted == null)
            {
                repair.Regions.Add(new Region(line, line, error, lines[line]));
                foreach (Match m in Regex.Matches(text, @"\b(?:class|interface|enum)\s+(\w+)")) repair.RemovedNames.Add(m.Groups[1].Value);
                repair.Tree = null;
                return repair;
            }

            repair.Regions.Add(accepted);
            foreach (Match m in Regex.Matches(accepted.Text, @"(?m)(?:^|[(,:])\s*(?:(?:public|private|protected|internal|static|readonly|final|virtual|override|abstract|new|class|interface|enum|const)\s+)*(?:[\w.<>\[\], ?]+?\s+)?@?(\w+)\s*(?:=(?!=)|;|\(|\bin\b|$)"))
                repair.RemovedNames.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(accepted.Text, @"\b(?:class|interface|enum)\s+([\w.]+)"))
                repair.RemovedNames.Add(m.Groups[1].Value.Split('.').Last());
        }
    }

    private static List<Diagnostic> Errors(SyntaxTree tree) =>
        tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).OrderBy(d => d.Location.SourceSpan.Start).ToList();

    private static int LineOf(Diagnostic d) => d.Location.GetLineSpan().StartLinePosition.Line;

    private static int Indent(string line)
    {
        var n = 0;
        foreach (var c in line)
        {
            if (c == ' ') n++;
            else if (c == '\t') n += 4;
            else break;
        }
        return n;
    }

    private static bool IsOpener(string line) => line.TrimStart().StartsWith('{');
    private static bool IsCloser(string line) => line.Trim() is "}" or "};" or "});";

    private static int Prev(string[] lines, int i)
    {
        do i--; while (i >= 0 && string.IsNullOrWhiteSpace(lines[i]));
        return i;
    }

    private static int Next(string[] lines, int i)
    {
        do i++; while (i < lines.Length && string.IsNullOrWhiteSpace(lines[i]));
        return i;
    }

    private static bool EndsStatement(string line)
    {
        var t = Regex.Replace(line, @"\s//[^""]*$", "").Trim();
        return t.EndsWith(';') || t.EndsWith('{') || t.EndsWith('}') || t.StartsWith("//") || t.EndsWith("*/") || t.StartsWith('*')
            || (t.StartsWith('[') && t.EndsWith(']')) || t.EndsWith(':') && !t.Contains('?');
    }

    private static IEnumerable<(int, int, string)> Candidates(string[] lines, int line)
    {
        var current = lines[line].Trim();
        if (current.StartsWith('[') && current.EndsWith(']')) yield return (line, line, "");

        // Innermost to outermost enclosing blocks, found by indentation.
        var blocks = EnclosingBlocks(lines, line).ToList();
        if (blocks.Count > 0)
        {
            var (start, end) = Statement(lines, line, blocks[0]);
            if (start >= 0)
            {
                yield return (start, end, "");
                if (!TypeHeader.IsMatch(lines[blocks[0].Header])) yield return (start, end, "throw null;");
            }
        }

        foreach (var b in blocks)
        {
            var header = lines[b.Header];
            if (Regex.IsMatch(header, @"\bnamespace\b")) yield break;
            if (!TypeHeader.IsMatch(header))
            {
                yield return (b.Open, b.Close, "{ throw null; }");
                var (start, end) = Statement(lines, b.Header, (-1, b.Header, b.Close));
                if (start >= 0 && end >= b.Close && Control.IsMatch(lines[start].Trim())) yield return (start, end, "");
            }
            else if (Indent(header) <= 4)
            {
                yield break;
            }

            var top = b.Header;
            for (var p = Prev(lines, top); p >= 0 && lines[p].Trim().StartsWith('['); p = Prev(lines, p)) top = p;
            yield return (top, b.Close, "");
        }
    }

    private static IEnumerable<(int Open, int Header, int Close)> EnclosingBlocks(string[] lines, int line)
    {
        var limit = Indent(lines[line]) + (IsOpener(lines[line]) || IsCloser(lines[line]) ? 1 : 0);
        for (var i = line; i >= 0; i--)
        {
            if (!IsOpener(lines[i]) || Indent(lines[i]) >= limit) continue;
            var indent = Indent(lines[i]);
            var header = Prev(lines, i);
            if (header < 0) yield break;
            // Multi-line signatures.
            for (var p = Prev(lines, header); p >= 0 && !EndsStatement(lines[p]) && !IsOpener(lines[p]) && header - p < 3; p = Prev(lines, p)) header = p;
            var close = -1;
            for (var j = Math.Max(i + 1, line); j < lines.Length; j++)
            {
                if (IsCloser(lines[j]) && Indent(lines[j]) == indent) { close = j; break; }
            }
            if (close < 0) continue;
            limit = indent;
            yield return (i, header, close);
        }
    }

    private static (int, int) Statement(string[] lines, int line, (int Open, int Header, int Close) block)
    {
        var start = line;
        if (IsOpener(lines[start]) || IsCloser(lines[start]))
        {
            if (block.Open >= 0 && (start == block.Open || start == block.Close)) return (-1, -1);
        }

        while (true)
        {
            var p = Prev(lines, start);
            if (p < 0 || p <= block.Open) break;
            var t = lines[start].Trim();
            var prev = lines[p].Trim();
            var linked = !EndsStatement(prev) && !IsOpener(prev) || Continuation.IsMatch(t) || IsOpener(t);
            if (!linked) break;
            if (Continuation.IsMatch(t) && IsCloser(prev))
            {
                var open = p - 1;
                while (open > block.Open && open >= 0 && !(IsOpener(lines[open]) && Indent(lines[open]) == Indent(lines[p]))) open--;
                if (open <= block.Open) break;
                p = Prev(lines, open);
            }
            start = p;
        }

        var end = start;
        while (end < lines.Length - 1)
        {
            var t = lines[end].Trim();
            var n = Next(lines, end);
            if (n >= lines.Length || block.Open >= 0 && n >= block.Close) break;
            var nt = lines[n].Trim();
            if (IsOpener(lines[n]) || IsOpener(lines[end]) && t != "{ }" && !(t.StartsWith('{') && t.EndsWith('}')))
            {
                var open = IsOpener(lines[end]) ? end : n;
                var close = open + 1;
                while (close < lines.Length && !(IsCloser(lines[close]) && Indent(lines[close]) == Indent(lines[open]))) close++;
                if (close >= lines.Length) return (-1, -1);
                end = close;
                var after = Next(lines, end);
                if (after < lines.Length && Continuation.IsMatch(lines[after].Trim())) { end = after; continue; }
                break;
            }
            if (EndsStatement(t) && !Continuation.IsMatch(nt)) break;
            if (IsCloser(nt)) break;
            end = n;
        }

        return end >= line ? (start, end) : (-1, -1);
    }
}
