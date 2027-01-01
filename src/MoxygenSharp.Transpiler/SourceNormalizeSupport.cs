using System.Text.Json;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Rewrites Apex spellings into the canonical forms later passes expect, before any analysis runs.
internal static class SourceNormalizeSupport
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    [ThreadStatic] private static string prefix;
    [ThreadStatic] private static HashSet<string> ownTypes;
    [ThreadStatic] private static HashSet<string> ownObjects;

    public static void Begin(string dir, IEnumerable<string> classFiles, IEnumerable<string> roots, string ns)
    {
        End();
        if (ns == "Moxygen") return;
        var found = FindNamespace(dir);
        if (string.IsNullOrEmpty(found) || !Regex.IsMatch(found, @"^[A-Za-z]\w*$")) return;
        prefix = found;
        ownTypes = classFiles.Select(Path.GetFileNameWithoutExtension).ToHashSet(StringComparer.OrdinalIgnoreCase);
        ownObjects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
            foreach (var path in Directory.EnumerateFileSystemEntries(root, "*__*", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(path).Split('.')[0];
                if (name.Contains("__")) ownObjects.Add(name);
            }
    }

    public static void End()
    {
        prefix = null;
        ownTypes = null;
        ownObjects = null;
    }

    private static string FindNamespace(string dir)
    {
        for (var d = new DirectoryInfo(Path.GetFullPath(dir)); d != null; d = d.Parent)
        {
            var file = Path.Combine(d.FullName, "sfdx-project.json");
            if (!File.Exists(file)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("namespace", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            }
            catch (JsonException) { return null; }
        }

        return null;
    }

    private static readonly Regex FinalParamSpaced = new(@"(?<=[(,])\s*final\s+(?=[A-Za-z_])", I);
    private static readonly Regex DeclKeyword = new(@"(?<![\w.])(class|interface|enum)\b(?=\s+[A-Za-z_]\w*\s*(?:\{|implements\b|extends\b))", I);
    private static readonly Regex HeaderKeyword = new(@"(?<=\b(?:class|interface)\s+\w+\s+(?:extends\s+[\w.<>]+\s+)?)(implements|extends)\b(?=\s+[A-Za-z_])", I);
    private static readonly Regex ArrayType = new(@"(?<![\w.])(?<t>[A-Za-z_]\w*(?:\.\w+)*)\s*(?<d>(?:\[\s*\]\s*){2,})", I);
    private static readonly Regex ArrayClass = new(@"(?<![\w.])(?<t>[A-Za-z_]\w*(?:\.\w+)*)\s*\[\s*\]\s*\.\s*class\b", I);
    private static readonly Regex IdCast = new(@"(?<=\(\s*)id(?=\s*\)\s*[A-Za-z_('])", I);
    private static readonly Regex RawComparator = new(@"(?<![\w.])(?:System\s*\.\s*)?Comparator(?=\s+[A-Za-z_]\w*\s*[=;,)])|(?<=(?:\b(?:implements|extends)|,)\s*)(?:System\s*\.\s*)?Comparator(?=\s*[{,]\s*(?:\{|[A-Za-z_]|\}|//|$))", RegexOptions.Compiled);
    private static readonly Regex DateLiteralName = new(@"(?<![\w])(?:last|next|this)_(?:week|month|90_days|n_days)\b", I);
    private static readonly Regex DivideByZero = new(@"(?<=(?<![\w.])\d+\s*/\s*)0(?![\w.])", I);
    private static readonly Regex UnaryPlus = new(@"(?<!\+)\+(?=\s*\u0001)", I);
    private static readonly Regex LongShift = new(@"(?<=(?:>>|<<)\s*)([A-Za-z_][\w.]*\.longValue\s*\(\s*\))", I);
    private static readonly Regex Query = new(@"\[\s*(?:select|find)\b", I);


    public static string Apply(string apex, string ns)
    {
        if (ns == "Moxygen" || string.IsNullOrEmpty(apex)) return apex;
        if (prefix != null) apex = StripNamespace(apex);

        var masked = SourceScanner.Mask(apex, false);
        var queries = new List<(int S, int E)>();
        foreach (Match q in Query.Matches(masked))
        {
            var c = SourceScanner.FindClose(masked, q.Index);
            if (c > 0) queries.Add((q.Index, c));
        }

        bool InQuery(int at) => queries.Any(q => at > q.S && at < q.E);
        var edits = new List<(int, int, string)>();
        void Each(Regex rx, Func<Match, string> map)
        {
            foreach (Match m in rx.Matches(masked))
            {
                if (InQuery(m.Index)) continue;
                var r = map(m);
                if (r != null && r != m.Value) edits.Add((m.Index, m.Length, r));
            }
        }

        Each(FinalParamSpaced, _ => "");
        char Before(Match m) { var b = SourceScanner.PrevNonSpace(masked, m.Index - 1); return b < 0 ? ';' : masked[b]; }
        Each(DeclKeyword, m => Before(m) == '.' ? null : m.Value.ToLowerInvariant());
        Each(HeaderKeyword, m => m.Value.ToLowerInvariant());
        Each(ArrayType, m =>
        {
            var t = m.Groups["t"].Value;
            var n = m.Groups["d"].Value.Count(c => c == '[');
            return string.Concat(Enumerable.Repeat("List<", n)) + t + new string('>', n) + (char.IsWhiteSpace(m.Value[^1]) ? " " : "");
        });
        Each(ArrayClass, m => "List<" + m.Groups["t"].Value + ">.class");
        Each(IdCast, m =>
        {
            var open = SourceScanner.PrevNonSpace(masked, m.Index - 1);
            var b = SourceScanner.PrevNonSpace(masked, open - 1);
            if (b >= 0 && (SourceScanner.IsIdent(masked[b]) || masked[b] is ')' or ']') && !Regex.IsMatch(masked.Substring(Math.Max(0, b - 6), Math.Min(7, b + 1)), @"\breturn$", RegexOptions.IgnoreCase)) return null;
            var close = masked.IndexOf(')', m.Index);
            var after = SourceScanner.NextNonSpace(masked, close + 1);
            if (Regex.IsMatch(masked.Substring(after, Math.Min(12, masked.Length - after)), @"^instanceof\b", RegexOptions.IgnoreCase)) return null;
            return "Id";
        });
        if (apex.Contains("Comparator", StringComparison.OrdinalIgnoreCase) && !Regex.IsMatch(masked, @"\b(class|interface)\s+Comparator\b", RegexOptions.IgnoreCase))
            Each(RawComparator, m =>
            {
                var b = SourceScanner.PrevNonSpace(masked, m.Index - 1);
                var head = masked.Substring(Math.Max(0, b - 12), Math.Min(13, b + 1));
                return Regex.IsMatch(head, @"\b(new|return|throw|case|when|else)$", RegexOptions.IgnoreCase) ? null : "Comparator<Object>";
            });
        Each(DateLiteralName, m => m.Value + "_kw");
        Each(LongShift, m => "Integer.valueOf(" + m.Groups[1].Value + ")");
        Each(DivideByZero, _ => "Integer.valueOf('0')");
        Each(UnaryPlus, m =>
        {
            var b = SourceScanner.PrevNonSpace(masked, m.Index - 1);
            return b >= 0 && masked[b] is '=' or '(' or ',' ? "" : null;
        });
        if (edits.Count == 0) return apex;
        return SourceScanner.Apply(apex, edits.DistinctBy(e => e.Item1).ToList());
    }

    // A project's own namespace prefix is optional in its source.
    private static string StripNamespace(string apex)
    {
        if (apex.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) < 0) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Regex.Matches(masked, @"(?<![\w.])" + prefix + @"\s*\.\s*(?=(?<n>[A-Za-z_]\w*))", RegexOptions.IgnoreCase))
            if (ownTypes.Contains(m.Groups["n"].Value)) edits.Add((m.Index, m.Length, ""));
        foreach (Match m in Regex.Matches(masked, @"(?<![\w])" + prefix + @"__(?=(?<n>[A-Za-z]\w*__(?:c|r|e|mdt|b|x|s|pc|pr|Share|History|Feed|ChangeEvent|kav))\b)", RegexOptions.IgnoreCase))
        {
            var n = m.Groups["n"].Value;
            if (ownObjects.Contains(prefix + "__" + n)) continue;
            edits.Add((m.Index, m.Length, ""));
        }

        return SourceScanner.Apply(apex, edits);
    }
}
