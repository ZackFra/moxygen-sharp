using System.Diagnostics;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using MoxygenSharp.Moxygen;
using MoxygenSharp.Transpiler;

namespace MoxygenSharp.Cli;

/// <summary>
/// Transpiles a whole project and reports every compile error. csc stops after syntax errors
/// and again after declaration errors, so this compiles in-process with Roslyn: regions with
/// syntax errors are cut out (or the file is excluded) and all remaining diagnostics are collected.
/// </summary>
internal static class Check
{
    private const string Usage = "moxygen-sharp check <dir> [--report out.json] [--top N] [--strict]\n       moxygen-sharp check --summarize <report.json>... [--top N]";
    private const string Transpile = "transpile", Syntax = "syntax", Compile = "compile";
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    internal sealed class CheckError
    {
        public string Stage { get; set; }
        public string Code { get; set; }
        public string Message { get; set; }
        public string Cluster { get; set; }
        public string File { get; set; }
        public int Line { get; set; }
        public string Source { get; set; }
        public string GeneratedFile { get; set; }
        public int GeneratedLine { get; set; }
        public string Generated { get; set; }
        public bool Cascade { get; set; }
    }

    internal sealed class Cluster
    {
        public string Stage { get; set; }
        public string Code { get; set; }
        public string Message { get; set; }
        public int Count { get; set; }
        public int Files { get; set; }
        public CheckError Example { get; set; }
    }

    internal sealed class Summary
    {
        public int Files { get; set; }
        public int CleanFiles { get; set; }
        public int TranspileErrors { get; set; }
        public int SyntaxErrors { get; set; }
        public int CompileErrors { get; set; }
        public int CascadeErrors { get; set; }
        public int ExcludedFiles { get; set; }
        public int Clusters { get; set; }
    }

    internal sealed class Report
    {
        public string Directory { get; set; }
        public long DurationMs { get; set; }
        public Summary Summary { get; set; }
        public List<string> Excluded { get; set; } = new();
        public List<Cluster> Clusters { get; set; } = new();
        public List<CheckError> Errors { get; set; } = new();
    }

    public static int Run(string[] args)
    {
        string dir = null, reportPath = null;
        var top = 25;
        var strict = false;
        var summarize = args.Length > 1 && args[1] == "--summarize";
        var inputs = new List<string>();
        for (var i = summarize ? 2 : 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--report" when !summarize && i + 1 < args.Length: reportPath = args[++i]; break;
                case "--strict" when !summarize: strict = true; break;
                case "--top" when i + 1 < args.Length:
                    if (!int.TryParse(args[++i], out top) || top < 0) return UsageError("--top must be a non-negative number");
                    break;
                default:
                    if (args[i].StartsWith("--") || dir != null) return UsageError($"Unexpected argument '{args[i]}'");
                    if (summarize) inputs.Add(args[i]); else dir = args[i];
                    break;
            }
        }

        if (summarize) return inputs.Count == 0 ? UsageError(null) : Summarize(inputs, top);
        if (dir == null) return UsageError(null);
        if (!Directory.Exists(dir)) return UsageError($"Directory not found: {dir}");

        var work = Path.Combine(Path.GetTempPath(), "moxygen-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = Analyze(dir, work);
            if (report == null) return UsageError($"No Apex sources found in {dir}");
            Print(report, top);
            if (reportPath != null)
            {
                var full = Path.GetFullPath(reportPath);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllText(full, JsonSerializer.Serialize(report, Json) + "\n");
            }
            return strict && report.Errors.Count > 0 ? 1 : 0;
        }
        finally
        {
            try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static int UsageError(string message)
    {
        if (message != null) Console.Error.WriteLine(message);
        Console.Error.WriteLine("Usage: " + Usage);
        return 2;
    }

    private static Report Analyze(string dir, string work)
    {
        var clock = Stopwatch.StartNew();
        var root = Path.GetFullPath(dir);
        string Rel(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');
        var errors = new List<CheckError>();
        var report = new Report { Directory = dir };

        IReadOnlyList<TranspileResult> results;
        try
        {
            results = ApexTranspiler.ConvertDirectory(root, work, "UserApex", includeTests: true);
        }
        catch (Exception ex)
        {
            // A project-wide transpiler crash: fall back to one file at a time so the rest is still measured.
            var message = $"{ex.GetType().Name}: {ex.Message.Split('\n')[0]}";
            errors.Add(new CheckError { Stage = Transpile, Code = "TRANSPILE", Message = message, Cluster = CheckNormalizer.NormalizeTranspile(message), File = "(project)" });
            results = TranspileIndividually(root, work);
        }

        if (results.Count == 0 && errors.Count == 0) return null;

        var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sources = new Dictionary<string, string>();
        foreach (var r in results)
        {
            var output = Path.GetFullPath(r.OutputPath);
            if (r.Success) { sources[output] = r.SourcePath; continue; }
            removed.Add(Path.GetFileNameWithoutExtension(r.SourcePath));
            var m = Regex.Match(r.Error ?? "", @"[Ll]ine (\d+)");
            var line = m.Success ? int.Parse(m.Groups[1].Value) : 0;
            var text = File.ReadAllLines(r.SourcePath);
            errors.Add(new CheckError
            {
                Stage = Transpile, Code = "TRANSPILE", Message = r.Error, Cluster = CheckNormalizer.NormalizeTranspile(r.Error),
                File = Rel(r.SourcePath), Line = line, Source = Snippet(text, line - 1)
            });
        }

        var options = new CSharpParseOptions(LanguageVersion.CSharp13);
        var maps = new Dictionary<string, CheckSourceMap>();
        var generated = new Dictionary<string, string[]>();
        var removedIn = new Dictionary<string, HashSet<string>>();
        var trees = new List<SyntaxTree>();
        var pending = new List<(string Path, Diagnostic D, string Region)>();
        var projectTypes = new HashSet<string>(results.Select(r => Path.GetFileNameWithoutExtension(r.SourcePath)));
        var projectMembers = new HashSet<string>();
        var projectEnums = new HashSet<string>();
        var membersByType = new Dictionary<string, HashSet<string>>();

        foreach (var path in Directory.GetFiles(work, "*.cs").Select(Path.GetFullPath).OrderBy(p => p, StringComparer.Ordinal))
        {
            var text = File.ReadAllText(path);
            generated[path] = text.Split('\n');
            if (sources.TryGetValue(path, out var source))
            {
                maps[path] = new CheckSourceMap(File.ReadAllText(source), text);
                foreach (Match m in Regex.Matches(text, @"(?m)^    (?:\w+ )*(?:class|interface|enum) (\w+)")) projectTypes.Add(m.Groups[1].Value);
            }

            var repair = CheckSyntaxRepair.Repair(path, text, options);
            foreach (var region in repair.Regions) pending.Add((path, region.Error, region.Text));
            if (repair.Tree == null)
            {
                report.Excluded.Add(sources.TryGetValue(path, out var s) ? Rel(s) : Path.GetFileName(path));
                removed.UnionWith(repair.RemovedNames);
                continue;
            }

            removedIn[path] = repair.RemovedNames;
            trees.Add(repair.Tree);
            if (maps.ContainsKey(path))
            {
                foreach (var type in repair.Tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>())
                {
                    if (!membersByType.TryGetValue(type.Identifier.ValueText, out var own)) membersByType[type.Identifier.ValueText] = own = new HashSet<string>();
                    if (type is EnumDeclarationSyntax en) own.UnionWith(en.Members.Select(m => m.Identifier.ValueText));
                    if (type is TypeDeclarationSyntax td)
                        foreach (var m in td.Members)
                            switch (m)
                            {
                                case MethodDeclarationSyntax x: own.Add(x.Identifier.ValueText); break;
                                case PropertyDeclarationSyntax x: own.Add(x.Identifier.ValueText); break;
                                case BaseTypeDeclarationSyntax x: own.Add(x.Identifier.ValueText); break;
                                case FieldDeclarationSyntax x: own.UnionWith(x.Declaration.Variables.Select(v => v.Identifier.ValueText)); break;
                            }
                }

                foreach (var node in repair.Tree.GetRoot().DescendantNodes())
                {
                    switch (node)
                    {
                        case MethodDeclarationSyntax x: projectMembers.Add(x.Identifier.ValueText); break;
                        case PropertyDeclarationSyntax x: projectMembers.Add(x.Identifier.ValueText); break;
                        case VariableDeclaratorSyntax x: projectMembers.Add(x.Identifier.ValueText); break;
                        case ParameterSyntax x: projectMembers.Add(x.Identifier.ValueText); break;
                        case ForEachStatementSyntax x: projectMembers.Add(x.Identifier.ValueText); break;
                        case EnumMemberDeclarationSyntax x: projectMembers.Add(x.Identifier.ValueText); break;
                        case EnumDeclarationSyntax x: projectMembers.Add(x.Identifier.ValueText); projectEnums.Add(x.Identifier.ValueText); break;
                        case BaseTypeDeclarationSyntax x: projectMembers.Add(x.Identifier.ValueText); break;
                    }
                }
            }
        }

        var runtimeTypes = typeof(Apex.System.SObject).Assembly.GetTypes().Where(t => !t.IsNested).Select(t => t.Name.Split('`')[0]);
        var normalizer = new CheckNormalizer(projectTypes, projectMembers, runtimeTypes, projectEnums, membersByType);
        CheckError Make(string stage, string path, Diagnostic d)
        {
            var message = d.GetMessage(CultureInfo.InvariantCulture);
            var line = path == null ? -1 : d.Location.GetLineSpan().StartLinePosition.Line;
            var e = new CheckError { Stage = stage, Code = d.Id, Message = message, File = "(build)" };
            if (path == null) return e;
            e.GeneratedFile = Path.GetFileName(path);
            e.GeneratedLine = line + 1;
            e.Generated = Snippet(generated[path], line);
            e.File = e.GeneratedFile;
            if (maps.TryGetValue(path, out var map))
            {
                e.File = Rel(sources[path]);
                var q = CheckNormalizer.QuotedParts(message);
                var hint = q.Length == 0 ? null : CheckNormalizer.Simple(d.Id is "CS1061" or "CS0117" or "CS1929" && q.Length > 1 ? q[1] : q[0]).Replace("(...)", "");
                e.Line = map.Map(line, hint);
                e.Source = Snippet(map.Apex, e.Line - 1);
            }
            return e;
        }

        foreach (var (path, d, region) in pending)
        {
            var e = Make(Syntax, path, d);
            var lines = generated[path];
            var context = string.Join('\n', lines.Skip(Math.Max(0, e.GeneratedLine - 2)).Take(1)) + "\n" + region;
            e.Cluster = CheckNormalizer.NormalizeSyntax(e.Message, context, lines[e.GeneratedLine - 1]);
            errors.Add(e);
        }

        var compilation = CSharpCompilation.Create("UserApex", trees, References(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, warningLevel: 0, concurrentBuild: true));
        var diagnostics = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        compilation = NumericConversionRepair.Repair(compilation, ref diagnostics, t => sources.ContainsKey(t.FilePath));
        foreach (var t in compilation.SyntaxTrees) if (sources.ContainsKey(t.FilePath)) generated[t.FilePath] = t.ToString().Split('\n');
        var seen = new HashSet<(string, int, string)>();
        foreach (var d in diagnostics.OrderBy(d => d.Location.SourceTree?.FilePath, StringComparer.Ordinal).ThenBy(d => d.Location.SourceSpan.Start).ThenBy(d => d.GetMessage(CultureInfo.InvariantCulture), StringComparer.Ordinal))
        {
            var path = d.Location.SourceTree?.FilePath;
            var e = Make(Compile, path, d);
            e.Cluster = Contextual(d) ?? normalizer.Normalize(e.Code, e.Message);
            // An unknown attribute is reported twice, with and without the Attribute suffix.
            if (e.Code == "CS0246" && !seen.Add((path, d.Location.SourceSpan.Start, e.Cluster))) continue;
            e.Cascade = IsCascade(e, removed, path != null ? removedIn[path] : null, projectTypes);
            errors.Add(e);
        }

        var primary = errors.Where(e => !e.Cascade).ToList();
        report.Errors = errors;
        report.Clusters = primary.GroupBy(e => (e.Stage, e.Cluster))
            .Select(g => new Cluster
            {
                Stage = g.Key.Stage,
                Code = g.GroupBy(e => e.Code).OrderByDescending(c => c.Count()).ThenBy(c => c.Key, StringComparer.Ordinal).First().Key,
                Message = g.Key.Cluster,
                Count = g.Count(),
                Files = g.Select(e => e.File).Distinct().Count(),
                Example = g.GroupBy(e => e.Message).OrderByDescending(m => m.Count()).SelectMany(m => m).FirstOrDefault(e => e.Source != null) ?? g.First()
            })
            .OrderByDescending(c => c.Count).ThenBy(c => c.Message, StringComparer.Ordinal).ToList();
        var failing = primary.Select(e => e.File).ToHashSet();
        report.Summary = new Summary
        {
            Files = results.Count,
            CleanFiles = results.Count(r => !failing.Contains(Rel(r.SourcePath))),
            TranspileErrors = primary.Count(e => e.Stage == Transpile),
            SyntaxErrors = primary.Count(e => e.Stage == Syntax),
            CompileErrors = primary.Count(e => e.Stage == Compile),
            CascadeErrors = errors.Count - primary.Count,
            ExcludedFiles = report.Excluded.Count,
            Clusters = report.Clusters.Count
        };
        report.DurationMs = clock.ElapsedMilliseconds;
        return report;
    }

    /// <summary>Clusters for errors whose cause is clear from the surrounding syntax.</summary>
    internal static string Contextual(Diagnostic d)
    {
        if (d.Id is not ("CS0246" or "CS0103" or "CS0118" or "CS0119") || d.Location.SourceTree == null) return null;
        var node = d.Location.SourceTree.GetRoot().FindNode(d.Location.SourceSpan, getInnermostNodeForTie: true);
        if (node.Parent is NameEqualsSyntax { Parent: AttributeArgumentSyntax }) return "Annotation parameter is not supported";
        if (node.Parent is AssignmentExpressionSyntax a && a.Left == node)
        {
            for (var p = a.Parent; p != null; p = p.Parent)
            {
                if (p is ObjectCreationExpressionSyntax o) return $"Field assignments in 'new {o.Type}(...)' were not translated";
                if (p is StatementSyntax or MemberDeclarationSyntax) break;
            }
        }
        return null;
    }

    /// <summary>Errors caused only by code that failed to transpile or was cut out for syntax errors.</summary>
    private static bool IsCascade(CheckError e, HashSet<string> removed, HashSet<string> local, HashSet<string> projectTypes)
    {
        var q = CheckNormalizer.QuotedParts(e.Message);
        if (q.Length == 0) return false;
        var name = e.Code switch
        {
            "CS0246" or "CS0103" or "CS0426" or "CS0234" => CheckNormalizer.Simple(q[0]),
            "CS1061" or "CS0117" when q.Length > 1 => q[1],
            _ => null
        };
        if (name == null) return false;
        if (e.Code is "CS0246" or "CS0103" or "CS0234" && removed.Contains(name)) return true;
        return local != null && local.Contains(name) && (e.Code is "CS0103" or "CS0246" || projectTypes.Contains(q[^1].Split('.')[0]) || projectTypes.Contains(q[0].Split('.')[0]));
    }

    internal static IReadOnlyList<TranspileResult> TranspileIndividually(string root, string work)
    {
        var results = new List<TranspileResult>();
        var scratch = Path.Combine(work, "single");
        var files = PackageDirectories.Files(root)
            .Where(f => f.EndsWith(".cls", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".trigger", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.Ordinal);
        foreach (var file in files)
        {
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
            var input = Path.Combine(scratch, "in");
            Directory.CreateDirectory(input);
            File.Copy(file, Path.Combine(input, Path.GetFileName(file)));
            var output = Path.Combine(work, Path.GetFileNameWithoutExtension(file) + ".cs");
            try
            {
                var r = ApexTranspiler.ConvertDirectory(input, Path.Combine(scratch, "out"), "UserApex", includeTests: true).Single();
                if (r.Success) File.Copy(r.OutputPath, output, true);
                results.Add(new TranspileResult { SourcePath = file, OutputPath = output, Success = r.Success, Error = r.Error });
            }
            catch (Exception ex)
            {
                results.Add(new TranspileResult { SourcePath = file, OutputPath = output, Success = false, Error = $"{ex.GetType().Name}: {ex.Message.Split('\n')[0]}" });
            }
        }
        return results;
    }

    internal static List<MetadataReference> References()
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location);
        var packs = Path.GetFullPath(Path.Combine(runtimeDir, "..", "..", "..", "packs", "Microsoft.NETCore.App.Ref"));
        var pack = Directory.Exists(packs)
            ? Directory.GetDirectories(packs).Where(d => Directory.Exists(Path.Combine(d, "ref", "net10.0")))
                .OrderByDescending(d => Version.TryParse(Path.GetFileName(d).Split('-')[0], out var v) ? v : new Version()).FirstOrDefault()
            : null;
        var framework = pack != null
            ? Directory.GetFiles(Path.Combine(pack, "ref", "net10.0"), "*.dll")
            : ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Where(f => Path.GetDirectoryName(f) == runtimeDir).ToArray();
        var libraries = new[] { typeof(Apex.System.SObject), typeof(MoxygenBootstrap), typeof(NUnit.Framework.TestAttribute) }.Select(t => t.Assembly.Location);
        return framework.Concat(libraries).Select(f => (MetadataReference)MetadataReference.CreateFromFile(f)).ToList();
    }

    private static string Snippet(string[] lines, int index)
    {
        if (index < 0 || index >= lines.Length) return null;
        var s = Regex.Replace(lines[index], @"\s+", " ").Trim();
        return s.Length > 160 ? s[..160] + "..." : s;
    }

    private static string Location(CheckError e) =>
        e.Line > 0 ? $"{e.File}:{e.Line}" : e.GeneratedFile != null ? $"{e.File} ({e.GeneratedFile}:{e.GeneratedLine})" : e.File;

    private static string Rate(int part, int total) => (total == 0 ? 0 : 100.0 * part / total).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    private static void Print(Report r, int top)
    {
        var s = r.Summary;
        Console.WriteLine($"{r.Directory}: {s.CleanFiles}/{s.Files} files clean ({Rate(s.CleanFiles, s.Files)}) in {(r.DurationMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)}s");
        Console.WriteLine($"{s.TranspileErrors} transpile, {s.SyntaxErrors} syntax, {s.CompileErrors} compile errors in {s.Clusters} clusters ({s.CascadeErrors} knock-on errors ignored, {s.ExcludedFiles} files excluded)");
        foreach (var c in r.Clusters.Take(top))
        {
            Console.WriteLine($"{c.Count,6}  [{c.Code}] {c.Message}");
            PrintExample("", c.Example);
        }
        if (r.Clusters.Count > top) Console.WriteLine($"  ... {r.Clusters.Count - top} more clusters (use --top N or --report)");
    }

    private static void PrintExample(string prefix, CheckError e)
    {
        Console.WriteLine($"        e.g. {prefix}{Location(e)}");
        var text = e.Source ?? e.Generated;
        if (!string.IsNullOrEmpty(text)) Console.WriteLine($"             {text}");
    }

    private static int Summarize(List<string> paths, int top)
    {
        var reports = new List<(string Name, Report Report)>();
        foreach (var p in paths)
        {
            if (!File.Exists(p)) return UsageError($"Report not found: {p}");
            reports.Add((Path.GetFileNameWithoutExtension(p), JsonSerializer.Deserialize<Report>(File.ReadAllText(p), Json)));
        }

        var width = Math.Max(8, reports.Max(r => r.Name.Length) + 2);
        string Row(string name, params object[] cells) =>
            name.PadRight(width) + string.Concat(cells.Select(c => Convert.ToString(c, CultureInfo.InvariantCulture).PadLeft(11)));
        string Line(string name, IEnumerable<Summary> all)
        {
            var l = all.ToList();
            int files = l.Sum(s => s.Files), clean = l.Sum(s => s.CleanFiles);
            return Row(name, files, clean, Rate(clean, files), l.Sum(s => s.TranspileErrors), l.Sum(s => s.SyntaxErrors), l.Sum(s => s.CompileErrors), l.Sum(s => s.CascadeErrors));
        }

        Console.WriteLine(Row("project", "files", "clean", "rate", "transpile", "syntax", "compile", "knock-on"));
        foreach (var (name, r) in reports) Console.WriteLine(Line(name, new[] { r.Summary }));
        Console.WriteLine(Line("ALL", reports.Select(r => r.Report.Summary)));

        var clusters = reports.SelectMany(r => r.Report.Clusters.Select(c => (r.Name, Cluster: c)))
            .GroupBy(x => (x.Cluster.Stage, x.Cluster.Message))
            .Select(g => (g.Key.Message, Count: g.Sum(x => x.Cluster.Count), Projects: g.Count(), Best: g.OrderByDescending(x => x.Cluster.Count).First()))
            .OrderByDescending(c => c.Count).ThenByDescending(c => c.Projects).ThenBy(c => c.Message, StringComparer.Ordinal).ToList();
        Console.WriteLine();
        Console.WriteLine($"Top {Math.Min(top, clusters.Count)} of {clusters.Count} error clusters");
        var rank = 0;
        foreach (var c in clusters.Take(top))
        {
            Console.WriteLine($"{++rank,3}. {c.Count,6}  ({c.Projects} proj)  [{c.Best.Cluster.Code}] {c.Message}");
            PrintExample(c.Best.Name + "/", c.Best.Cluster.Example);
        }
        return 0;
    }
}
