using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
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
/// Runs the tests of a project that does not fully compile. Files with compile errors are
/// dropped, then the files that depended on them, until the remainder compiles. Tests run in
/// a worker process that is killed and resumed after any test that hangs or crashes.
/// </summary>
internal static class CheckRun
{
    private const string Usage = "moxygen-sharp check-run <dir> [--report out.json] [--timeout seconds] [--transpile-timeout seconds] [--top N] [--isolate] [--strict]\n       moxygen-sharp check-run --summarize <report.json>... [--report out.json] [--top N]";
    private const string Pass = "pass", Fail = "fail", Timeout = "timeout", Crash = "crash", Blocked = "blocked", Missing = "not-discovered";
    private const string Marker = "@@check-run ";
    // C# 14 rebinds a member named "field" inside property accessors, a common Apex name.
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.CSharp13);
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    internal sealed class TestResult
    {
        public string Class { get; set; }
        public string Method { get; set; }
        public string File { get; set; }
        public string Status { get; set; }
        public string Error { get; set; }
        public string Cluster { get; set; }
        public string Location { get; set; }
        public string Detail { get; set; }
        public string Source { get; set; }
        public string BlockedBy { get; set; }
        public long? DurationMs { get; set; }
    }

    internal sealed class DroppedFile
    {
        public string File { get; set; }
        public string Reason { get; set; }
        public string RootCause { get; set; }
        public string Error { get; set; }
        public string Cluster { get; set; }
        public string Generated { get; set; }
    }

    internal sealed class Cluster
    {
        public string Cause { get; set; }
        public int Count { get; set; }
        public int Projects { get; set; } = 1;
        public string Example { get; set; }
        public string Detail { get; set; }
    }

    internal sealed class Summary
    {
        public int Files { get; set; }
        public int CompiledFiles { get; set; }
        public int DroppedForErrors { get; set; }
        public int DroppedAsDependents { get; set; }
        public int Total { get; set; }
        public int Runnable { get; set; }
        public int Passed { get; set; }
        public int Failed { get; set; }
        public int TimedOut { get; set; }
        public int NotDiscovered { get; set; }
    }

    internal sealed class Report
    {
        public string Directory { get; set; }
        public double TimeoutSeconds { get; set; }
        public bool Isolate { get; set; }
        public long DurationMs { get; set; }
        public int CompileRounds { get; set; }
        public Summary Summary { get; set; }
        public List<Cluster> FailureClusters { get; set; } = new();
        public List<Cluster> BlockedClusters { get; set; } = new();
        public List<string> TrimmedSupport { get; set; } = new();
        public List<DroppedFile> Dropped { get; set; } = new();
        public List<TestResult> Tests { get; set; } = new();
    }

    private sealed record Message(int Index, string Status, string Error = null, string Location = null, long Ms = 0, string Detail = null, string Source = null);

    public static int Run(string[] args)
    {
        if (args.Length == 5 && args[1] == "--transpile-worker") return CheckRunTranspile.Worker(args[2], args[3], args[4]);
        if (args.Length == 5 && args[1] == "--worker") return Worker(args[2], int.Parse(args[3]), int.Parse(args[4]));

        string dir = null, reportPath = null;
        var top = 25;
        var timeout = 10.0;
        var transpileTimeout = 60.0;
        bool strict = false, isolate = false;
        var summarize = args.Length > 1 && args[1] == "--summarize";
        var inputs = new List<string>();
        for (var i = summarize ? 2 : 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--report" when i + 1 < args.Length: reportPath = args[++i]; break;
                case "--strict" when !summarize: strict = true; break;
                case "--isolate" when !summarize: isolate = true; break;
                case "--timeout" when !summarize && i + 1 < args.Length:
                    if (!double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out timeout) || timeout <= 0)
                        return UsageError("--timeout must be a positive number of seconds");
                    break;
                case "--transpile-timeout" when !summarize && i + 1 < args.Length:
                    if (!double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out transpileTimeout) || transpileTimeout <= 0)
                        return UsageError("--transpile-timeout must be a positive number of seconds");
                    break;
                case "--top" when i + 1 < args.Length:
                    if (!int.TryParse(args[++i], out top) || top < 0) return UsageError("--top must be a non-negative number");
                    break;
                default:
                    if (args[i].StartsWith("--") || dir != null) return UsageError($"Unexpected argument '{args[i]}'");
                    if (summarize) inputs.Add(args[i]); else dir = args[i];
                    break;
            }
        }

        if (summarize) return inputs.Count == 0 ? UsageError(null) : Summarize(inputs, reportPath, top);
        if (dir == null) return UsageError(null);
        if (!Directory.Exists(dir)) return UsageError($"Directory not found: {dir}");

        var work = Path.Combine(Path.GetTempPath(), "moxygen-check-run-" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = new Report { Directory = dir, TimeoutSeconds = timeout, Isolate = isolate };
            if (!Execute(report, work, TimeSpan.FromSeconds(transpileTimeout))) return UsageError($"No Apex sources found in {dir}");
            Print(report, top);
            if (reportPath != null) Save(reportPath, report);
            return strict && report.Summary.Passed < report.Summary.Total ? 1 : 0;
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

    private static void Save(string path, object value)
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, JsonSerializer.Serialize(value, Json) + "\n");
    }

    private static bool Execute(Report report, string work, TimeSpan transpileLimit)
    {
        var clock = Stopwatch.StartNew();
        var root = Path.GetFullPath(report.Directory);
        string Rel(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');
        var generated = Path.Combine(work, "gen");

        var results = CheckRunTranspile.Run(root, work, generated, transpileLimit);
        if (results.Count == 0) return false;

        var sources = new Dictionary<string, string>();
        var dropped = new Dictionary<string, DroppedFile>();
        var droppedTypes = new Dictionary<string, DroppedFile>(StringComparer.OrdinalIgnoreCase);
        void Drop(string file, string name, string reason, string error, string cluster, DroppedFile cause = null)
        {
            var d = new DroppedFile { File = file, Reason = reason, Error = error, RootCause = cause?.RootCause ?? file, Cluster = cause?.Cluster ?? cluster };
            dropped[file] = d;
            droppedTypes[name] = d;
        }

        foreach (var r in results)
        {
            var file = Rel(r.SourcePath);
            var name = Path.GetFileNameWithoutExtension(r.SourcePath);
            if (r.SourcePath.EndsWith(".cls", StringComparison.OrdinalIgnoreCase))
                foreach (var method in FindTests(File.ReadAllText(r.SourcePath)))
                    report.Tests.Add(new TestResult { Class = name, Method = method, File = file });
            if (r.Success) sources[Path.GetFullPath(r.OutputPath)] = file;
            else Drop(file, name, "transpile", r.Error, CheckNormalizer.NormalizeTranspile(r.Error));
        }

        var trees = Directory.GetFiles(generated, "*.cs").Select(Path.GetFullPath).OrderBy(p => p, StringComparer.Ordinal)
            .Select(p => CSharpSyntaxTree.ParseText(File.ReadAllText(p), ParseOptions, p)).ToList();
        var normalizer = CreateNormalizer(trees.Where(t => sources.ContainsKey(t.FilePath)).ToList(), results);

        DroppedFile Cause(IEnumerable<Diagnostic> errors)
        {
            foreach (var e in errors)
                foreach (var q in CheckNormalizer.QuotedParts(e.GetMessage(CultureInfo.InvariantCulture)))
                    foreach (Match m in Regex.Matches(q, @"\w+"))
                        if (droppedTypes.TryGetValue(m.Value, out var d)) return d;
            return null;
        }

        void DropTree(SyntaxTree tree, List<Diagnostic> errors, bool syntax)
        {
            var first = errors[0];
            var message = first.GetMessage(CultureInfo.InvariantCulture);
            var cause = syntax ? null : Cause(errors);
            string cluster;
            if (syntax)
            {
                var lines = tree.GetText().Lines;
                var line = first.Location.GetLineSpan().StartLinePosition.Line;
                var region = string.Join('\n', Enumerable.Range(Math.Max(0, line - 1), Math.Min(lines.Count, line + 3) - Math.Max(0, line - 1)).Select(i => lines[i].ToString()));
                cluster = CheckNormalizer.NormalizeSyntax(message, region, lines[line].ToString());
            }
            else cluster = Check.Contextual(first) ?? normalizer.Normalize(first.Id, message);
            Drop(sources[tree.FilePath], Path.GetFileNameWithoutExtension(tree.FilePath), cause != null ? "dependency" : "compile",
                $"{first.Id}: {message}", $"[{first.Id}] {cluster}", cause);
            if (cause == null)
            {
                var at = tree.GetText().Lines.GetLineFromPosition(first.Location.SourceSpan.Start).ToString().Trim();
                dropped[sources[tree.FilePath]].Generated = Flatten(at, 500);
            }
        }

        foreach (var tree in trees.ToList())
        {
            var errors = Errors(tree.GetDiagnostics());
            if (errors.Count == 0) continue;
            trees.Remove(tree);
            if (sources.ContainsKey(tree.FilePath)) DropTree(tree, errors, true);
            else report.TrimmedSupport.Add($"{Path.GetFileName(tree.FilePath)}: {errors[0].Id}");
        }

        var compilation = CSharpCompilation.Create("UserApex", trees, Check.References(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, warningLevel: 0, concurrentBuild: true, optimizationLevel: OptimizationLevel.Debug));
        var dll = Path.Combine(work, "UserApex.dll");
        var built = false;
        while (compilation.SyntaxTrees.Any(t => sources.ContainsKey(t.FilePath)))
        {
            report.CompileRounds++;
            var errors = Errors(compilation.GetDiagnostics());
            if (errors.Any(NumericConversionRepair.Handles)) compilation = NumericConversionRepair.Repair(compilation, ref errors, t => sources.ContainsKey(t.FilePath));
            if (errors.Count == 0)
            {
                compilation = ConcatenationText.Apply(compilation, t => sources.ContainsKey(t.FilePath));
                if (CheckRunLazyStatics.Apply(compilation, t => sources.ContainsKey(t.FilePath), ParseOptions) is { } lazy) compilation = lazy;
                else
                {
                    var resettable = compilation;
                    foreach (var tree in compilation.SyntaxTrees.Where(t => sources.ContainsKey(t.FilePath)))
                    {
                        var rewritten = CheckRunStatics.Rewrite(tree);
                        if (rewritten != tree) resettable = resettable.ReplaceSyntaxTree(tree, rewritten);
                    }
                    if (Errors(resettable.GetDiagnostics()).Count == 0) compilation = resettable;
                }
                using var stream = File.Create(dll);
                var debug = compilation;
                foreach (var tree in compilation.SyntaxTrees.Where(t => t.Encoding == null))
                    debug = debug.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(tree.ToString(), ParseOptions, tree.FilePath, Encoding.UTF8));
                var emitted = debug.Emit(stream, options: new Microsoft.CodeAnalysis.Emit.EmitOptions(debugInformationFormat: Microsoft.CodeAnalysis.Emit.DebugInformationFormat.Embedded));
                if (!emitted.Success)
                {
                    stream.SetLength(0);
                    emitted = compilation.Emit(stream);
                }
                if (emitted.Success) { built = true; break; }
                errors = Errors(emitted.Diagnostics);
            }

            var byTree = errors.Where(e => e.Location.SourceTree != null).GroupBy(e => e.Location.SourceTree).ToList();
            if (byTree.Count == 0) throw new InvalidOperationException("Compilation failed: " + string.Join("; ", errors.Take(3)));
            var userTrees = byTree.Where(g => sources.ContainsKey(g.Key.FilePath)).ToList();
            foreach (var g in userTrees) DropTree(g.Key, g.ToList(), false);
            compilation = compilation.RemoveSyntaxTrees(userTrees.Select(g => g.Key));
            foreach (var g in byTree.Where(g => !sources.ContainsKey(g.Key.FilePath)))
                compilation = TrimSupport(compilation, g.Key, g.ToList(), report);
        }

        var runnable = new List<TestResult>();
        if (built)
        {
            foreach (var tree in compilation.SyntaxTrees.Where(t => sources.ContainsKey(t.FilePath)))
            {
                var file = sources[tree.FilePath];
                foreach (var m in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    if (!m.AttributeLists.SelectMany(a => a.Attributes).Any(a => a.Name.ToString() is "Test" or "TestAttribute")) continue;
                    if (m.Parent is not ClassDeclarationSyntax owner) continue;
                    var cls = string.Join('+', owner.AncestorsAndSelf().OfType<TypeDeclarationSyntax>().Reverse().Select(t => t.Identifier.ValueText));
                    var test = report.Tests.FirstOrDefault(t => t.File == file && t.Status == null && t.Method.Equals(m.Identifier.ValueText, StringComparison.OrdinalIgnoreCase));
                    // The transpiler renames methods that collide with a field.
                    if (test == null && m.Identifier.ValueText.EndsWith("_m", StringComparison.Ordinal))
                        test = report.Tests.FirstOrDefault(t => t.File == file && t.Status == null && t.Method.Equals(m.Identifier.ValueText[..^2], StringComparison.OrdinalIgnoreCase));
                    // Methods named after an Apex keyword get a suffix.
                    if (test == null && m.Identifier.ValueText.EndsWith("_kw", StringComparison.Ordinal))
                        test = report.Tests.FirstOrDefault(t => t.File == file && t.Status == null && t.Method.Equals(m.Identifier.ValueText[..^3], StringComparison.OrdinalIgnoreCase));
                    if (test == null) report.Tests.Add(test = new TestResult { File = file });
                    test.Class = cls;
                    test.Method = m.Identifier.ValueText;
                    test.Status = "pending";
                    runnable.Add(test);
                }
            }
        }

        foreach (var t in report.Tests.Where(t => t.Status == null))
        {
            if (dropped.TryGetValue(t.File, out var d))
            {
                t.Status = Blocked;
                t.BlockedBy = d.RootCause;
                t.Error = dropped[d.RootCause].Error;
                t.Cluster = d.Cluster;
            }
            else
            {
                t.Status = Missing;
                t.Error = "Test method was not found in the compiled output";
                t.Cluster = t.Error;
            }
        }

        if (runnable.Count > 0)
        {
            File.WriteAllText(dll + ".json", JsonSerializer.Serialize(runnable.Select(t => new[] { t.Class, t.Method })));
            var apexFiles = results.Where(r => r.Success).GroupBy(r => Path.GetFullPath(r.OutputPath)).ToDictionary(g => g.Key, g => g.First().SourcePath);
            CheckRunLines.Save(dll, compilation.SyntaxTrees.Where(t => apexFiles.ContainsKey(t.FilePath)).Select(t => (t.FilePath, apexFiles[t.FilePath], t.ToString())));
            Supervise(dll, runnable, TimeSpan.FromSeconds(report.TimeoutSeconds), report.Isolate);
            var names = new HashSet<string>(results.Select(r => Path.GetFileNameWithoutExtension(r.SourcePath)), StringComparer.OrdinalIgnoreCase);
            foreach (var tree in trees.Where(t => sources.ContainsKey(t.FilePath)))
                names.UnionWith(tree.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>().Select(t => t.Identifier.ValueText));
            foreach (var t in runnable.Where(t => t.Status != Pass)) t.Cluster = NormalizeFailure(t, names);
        }

        report.Dropped = dropped.Values.OrderBy(d => d.File, StringComparer.Ordinal).ToList();
        report.Tests = report.Tests.OrderBy(t => t.File, StringComparer.Ordinal).ThenBy(t => t.Method, StringComparer.Ordinal).ToList();
        var dependents = report.Dropped.Count(d => d.Reason == "dependency");
        report.Summary = new Summary
        {
            Files = results.Count,
            CompiledFiles = results.Count - report.Dropped.Count,
            DroppedForErrors = report.Dropped.Count - dependents,
            DroppedAsDependents = dependents,
            Total = report.Tests.Count,
            Runnable = runnable.Count,
            Passed = runnable.Count(t => t.Status == Pass),
            Failed = runnable.Count(t => t.Status is Fail or Crash),
            TimedOut = runnable.Count(t => t.Status == Timeout),
            NotDiscovered = report.Tests.Count(t => t.Status == Missing)
        };
        report.FailureClusters = Group(runnable.Where(t => t.Status != Pass), t => $"{t.Class}.{t.Method}" + (t.Location != null ? $" at {t.Location}" : ""));
        report.BlockedClusters = Group(report.Tests.Where(t => t.Status is Blocked or Missing), t => t.BlockedBy ?? t.File);
        report.DurationMs = clock.ElapsedMilliseconds;
        return true;
    }

    private static List<Diagnostic> Errors(IEnumerable<Diagnostic> all) =>
        all.Where(d => d.Severity == DiagnosticSeverity.Error)
            .OrderBy(d => d.Location.SourceTree?.FilePath, StringComparer.Ordinal).ThenBy(d => d.Location.SourceSpan.Start)
            .ThenBy(d => d.GetMessage(CultureInfo.InvariantCulture), StringComparer.Ordinal).ToList();

    private static List<Cluster> Group(IEnumerable<TestResult> tests, Func<TestResult, string> example) =>
        tests.GroupBy(t => t.Cluster).Select(g => new Cluster { Cause = g.Key, Count = g.Count(), Example = example(g.First()), Detail = g.First().Error })
            .OrderByDescending(c => c.Count).ThenBy(c => c.Cause, StringComparer.Ordinal).ToList();

    /// <summary>Generated support files (trigger registration, metadata) lose only the statements that fail.</summary>
    private static CSharpCompilation TrimSupport(CSharpCompilation compilation, SyntaxTree tree, List<Diagnostic> errors, Report report)
    {
        var root = tree.GetRoot();
        var statements = new HashSet<SyntaxNode>();
        foreach (var e in errors)
        {
            var node = root.FindNode(e.Location.SourceSpan, getInnermostNodeForTie: true);
            var statement = node.AncestorsAndSelf().OfType<ExpressionStatementSyntax>().FirstOrDefault();
            if (statement == null)
            {
                report.TrimmedSupport.Add($"{Path.GetFileName(tree.FilePath)}: whole file ({e.Id})");
                return compilation.RemoveSyntaxTrees(tree);
            }
            if (statements.Add(statement)) report.TrimmedSupport.Add($"{Path.GetFileName(tree.FilePath)}: {Flatten(statement.ToString(), 160)}");
        }
        var text = root.RemoveNodes(statements, SyntaxRemoveOptions.KeepNoTrivia).ToFullString();
        return compilation.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(text, ParseOptions, tree.FilePath));
    }

    private static CheckNormalizer CreateNormalizer(List<SyntaxTree> trees, IReadOnlyList<TranspileResult> results)
    {
        var types = new HashSet<string>(results.Select(r => Path.GetFileNameWithoutExtension(r.SourcePath)));
        var members = new HashSet<string>();
        var enums = new HashSet<string>();
        var byType = new Dictionary<string, HashSet<string>>();
        foreach (var node in trees.SelectMany(t => t.GetRoot().DescendantNodes()))
        {
            switch (node)
            {
                case BaseTypeDeclarationSyntax x:
                    members.Add(x.Identifier.ValueText);
                    if (x is EnumDeclarationSyntax) enums.Add(x.Identifier.ValueText);
                    if (x.Parent is not TypeDeclarationSyntax) types.Add(x.Identifier.ValueText);
                    else Own(x.Parent).Add(x.Identifier.ValueText);
                    break;
                case MethodDeclarationSyntax x: members.Add(x.Identifier.ValueText); Own(x.Parent).Add(x.Identifier.ValueText); break;
                case PropertyDeclarationSyntax x: members.Add(x.Identifier.ValueText); Own(x.Parent).Add(x.Identifier.ValueText); break;
                case EnumMemberDeclarationSyntax x: members.Add(x.Identifier.ValueText); Own(x.Parent).Add(x.Identifier.ValueText); break;
                case VariableDeclaratorSyntax x:
                    members.Add(x.Identifier.ValueText);
                    if (x.Parent?.Parent is FieldDeclarationSyntax f) Own(f.Parent).Add(x.Identifier.ValueText);
                    break;
                case ParameterSyntax x: members.Add(x.Identifier.ValueText); break;
                case ForEachStatementSyntax x: members.Add(x.Identifier.ValueText); break;
            }
        }
        var runtime = typeof(Apex.System.SObject).Assembly.GetTypes().Where(t => !t.IsNested).Select(t => t.Name.Split('`')[0]);
        return new CheckNormalizer(types, members, runtime, enums, byType);

        HashSet<string> Own(SyntaxNode parent)
        {
            var key = (parent as BaseTypeDeclarationSyntax)?.Identifier.ValueText ?? "";
            if (!byType.TryGetValue(key, out var set)) byType[key] = set = new HashSet<string>();
            return set;
        }
    }

    private static readonly Regex Annotation = new(@"@\w+(\s*\((?:[^()']|'[^']*')*\))?", RegexOptions.Compiled);
    private static readonly Regex IsTest = new(@"@istest\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TestMethod = new(@"\btestmethod\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>Finds test methods in Apex source so that tests in files that never compile are counted.</summary>
    internal static List<string> FindTests(string apex)
    {
        var text = Regex.Replace(CheckSourceMap.StripComments(apex), @"'(?:\\.|[^'\\\n])*'", "''");
        var found = new List<string>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is not ('{' or '}' or ';')) continue;
            if (c == '{')
            {
                var header = text[start..i];
                if (IsTest.IsMatch(header) || TestMethod.IsMatch(header))
                {
                    var bare = Annotation.Replace(header, " ");
                    var m = Regex.Match(bare, @"(\w+)\s*\(\s*\)\s*$");
                    if (m.Success && !Regex.IsMatch(bare, @"\b(class|interface|enum)\b", RegexOptions.IgnoreCase)) found.Add(m.Groups[1].Value);
                }
            }
            start = i + 1;
        }
        return found;
    }

    private static void Supervise(string dll, List<TestResult> tests, TimeSpan limit, bool isolate)
    {
        var next = 0;
        while (next < tests.Count)
        {
            var end = isolate ? next + 1 : tests.Count;
            var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var a in new[] { "exec", typeof(CheckRun).Assembly.Location, "check-run", "--worker", dll, next.ToString(CultureInfo.InvariantCulture), end.ToString(CultureInfo.InvariantCulture) })
                start.ArgumentList.Add(a);
            using var process = Process.Start(start);
            var stderr = process.StandardError.ReadToEndAsync();
            var started = false;
            while (true)
            {
                var read = process.StandardOutput.ReadLineAsync();
                if (!read.Wait(started ? limit : limit + TimeSpan.FromSeconds(120)))
                {
                    process.Kill(true);
                    process.WaitForExit();
                    if (!started) throw new TimeoutException("Test worker did not start");
                    var t = tests[next++];
                    t.Status = Timeout;
                    t.Error = $"Timed out after {limit.TotalSeconds.ToString(CultureInfo.InvariantCulture)}s";
                    t.DurationMs = (long)limit.TotalMilliseconds;
                    break;
                }

                var line = read.Result;
                if (line == null)
                {
                    process.WaitForExit();
                    if (next >= end) break;
                    var detail = stderr.Result.Split('\n').FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))?.Trim();
                    var error = $"Worker exited with code {process.ExitCode}" + (detail != null ? $": {detail}" : "");
                    if (!started) throw new InvalidOperationException(error);
                    tests[next].Status = Crash;
                    tests[next++].Error = error;
                    break;
                }

                var at = line.IndexOf(Marker, StringComparison.Ordinal);
                if (at < 0) continue;
                var m = JsonSerializer.Deserialize<Message>(line[(at + Marker.Length)..]);
                if (m.Status == "start") { started = true; next = m.Index; continue; }
                var test = tests[m.Index];
                test.Status = m.Status;
                test.Error = m.Error;
                test.Location = m.Location;
                test.Detail = m.Detail;
                test.Source = m.Source;
                test.DurationMs = m.Ms;
                next = m.Index + 1;
            }
        }
    }

    private static int Worker(string dll, int from, int to)
    {
        var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
        Console.SetOut(TextWriter.Null);
        Console.SetError(TextWriter.Null);
        void Send(Message m) => output.WriteLine(Marker + JsonSerializer.Serialize(m));
        var tests = JsonSerializer.Deserialize<string[][]>(File.ReadAllText(dll + ".json"));
        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);
        System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        CheckRunLines.Load(dll);
        MoxygenBootstrap.Reset();
        var resetStatics = CheckRunStatics.Create();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        for (var i = from; i < to; i++)
        {
            Send(new Message(i, "start"));
            var clock = Stopwatch.StartNew();
            var phase = "";
            try
            {
                var type = assembly.GetType("UserApex." + tests[i][0], true);
                var methods = type.GetMethods(flags);
                var method = methods.First(m => m.Name == tests[i][1] && m.GetCustomAttribute<Apex.ApexSharp.NUnit.TestAttribute>() != null);
                MoxygenBootstrap.Reset();
                if (i > from) resetStatics(assembly);
                Apex.System.StaticGeneration.Next();
                object instance = method.IsStatic ? null : Activator.CreateInstance(type, true);
                phase = "@TestSetup: ";
                foreach (var setup in methods.Where(m => m.GetCustomAttribute<NUnit.Framework.SetUpAttribute>() != null))
                    setup.Invoke(setup.IsStatic ? null : instance ?? Activator.CreateInstance(type, true), null);
                phase = "";
                // @TestSetup runs in its own transaction.
                if (methods.Any(m => m.GetCustomAttribute<NUnit.Framework.SetUpAttribute>() != null)) Apex.System.StaticGeneration.Next();
                method.Invoke(instance, null);
                Send(new Message(i, Pass, Ms: clock.ElapsedMilliseconds));
            }
            catch (Exception ex)
            {
                while (ex is TargetInvocationException or TypeInitializationException && ex.InnerException != null) ex = ex.InnerException;
                ex = Apex.System.Wide10MCompat.Reported(ex);
                var text = string.IsNullOrWhiteSpace(ex.Message) ? "(empty message)" : ex.Message;
                if (ex.InnerException != null) text += $" ({ex.InnerException.GetType().Name}: {ex.InnerException.Message})";
                Send(new Message(i, Fail, phase + $"{ex.GetType().Name}: {Flatten(text, 400)}", Locate(ex), clock.ElapsedMilliseconds,
                    ex.Data["detail"] is string detail ? Flatten(detail, 700) : null, CheckRunLines.Describe(ex) is { } source ? Flatten(source, 400) : null));
            }
        }
        return 0;
    }

    /// <summary>The innermost runtime frame followed by the innermost user frame.</summary>
    private static string Locate(Exception ex)
    {
        var frames = new StackTrace(ex).GetFrames().Select(f => f.GetMethod()).Where(m => m?.DeclaringType != null).ToList();
        string Name(MethodBase m)
        {
            var type = m.DeclaringType;
            while (type.Name.StartsWith('<') && type.DeclaringType != null) type = type.DeclaringType;
            var method = Regex.Match(m.Name, @"^<(\w+)>");
            return $"{type.Name.Split('`')[0]}.{(method.Success ? method.Groups[1].Value : m.Name)}";
        }
        bool IsUser(MethodBase m) => m.DeclaringType.Namespace == "UserApex";
        var user = frames.FirstOrDefault(IsUser);
        var inner = frames.FirstOrDefault(m => IsUser(m) || m.DeclaringType.Assembly == typeof(Apex.System.SObject).Assembly || m.DeclaringType.Assembly == typeof(MoxygenBootstrap).Assembly);
        var parts = new[] { inner, user }.Where(m => m != null).Select(Name).Distinct();
        var joined = string.Join(" <- ", parts);
        return joined.Length == 0 ? null : joined;
    }

    private static string NormalizeFailure(TestResult t, HashSet<string> projectTypes)
    {
        if (t.Status == Timeout) return "Timed out";
        var error = t.Error ?? "";
        // The same cause is grouped whether it surfaces in @TestSetup, in a trigger or in the test body.
        if (error.StartsWith("@TestSetup: ")) error = error[12..];
        var split = error.IndexOf(": ", StringComparison.Ordinal);
        var type = split < 0 ? error : error[..split];
        var message = split < 0 ? "" : error[(split + 2)..];
        var trigger = Regex.Match(message, @"caused by: (?:System\.)?(\w+): (.*?)(?:: \[[^\]]*\])?(?: \(\w+: .*)?$");
        if (type == "DmlException" && trigger.Success) { type = trigger.Groups[1].Value; message = trigger.Groups[2].Value; }

        if (type is "AssertException" or "AssertionException")
        {
            var shape = Regex.IsMatch(message, @"Expected:? .*(Actual|but was|but got)", RegexOptions.IgnoreCase) ? "expected and actual values differ"
                : Regex.IsMatch(message, @"(not|is) an instance of", RegexOptions.IgnoreCase) ? "instance type check failed"
                : "assertion failed";
            return $"{type}: {shape}";
        }

        message = Regex.Replace(message, @"(instead saw) "".*", "$1 <query>");
        message = Regex.Replace(message, @"\bApex\.(System|SObjects)\.", "");
        message = Regex.Replace(message, @"\b[a-zA-Z0-9]{3}[0-9A-Za-z]{12}(?:[0-9A-Za-z]{3})?\b", m => Regex.IsMatch(m.Value, @"\d") && Regex.IsMatch(m.Value, "[A-Za-z]") ? "<id>" : m.Value);
        message = Regex.Replace(message, @"\b\w+__(c|mdt|e|b|r|x)\b", "<custom>", RegexOptions.IgnoreCase);
        message = Regex.Replace(message, @"(UserApex\.)?\b[A-Za-z_]\w*", m =>
        {
            var w = m.Value.StartsWith("UserApex.") ? m.Value[9..] : m.Value;
            return projectTypes.Contains(w) ? "<type>" : m.Value;
        });
        message = Regex.Replace(message, @"\b\d+(\.\d+)?\b", "N");
        message = Regex.Replace(message, @"\s*\(Parameter '[^']*'\)", "");
        if (projectTypes.Contains(type)) return $"<user exception>";
        if (type is "NullReferenceException" or "NullPointerException" or "ArgumentNullException" or "IndexOutOfRangeException" or "ArgumentOutOfRangeException" or "KeyNotFoundException" && t.Location != null)
        {
            var frame = t.Location.Split(" <- ")[0];
            var owner = frame.Split('.')[0];
            return $"{type} in {(projectTypes.Contains(owner) ? "user code" : frame)}";
        }
        return $"{type}: {Flatten(message, 140)}";
    }

    private static string Flatten(string text, int max)
    {
        var flat = Regex.Replace(text ?? "", @"\s+", " ").Trim();
        return flat.Length > max ? flat[..max] + "..." : flat;
    }

    private static string Rate(int part, int total) => (total == 0 ? 0 : 100.0 * part / total).ToString("0.0", CultureInfo.InvariantCulture) + "%";

    private static void PrintClusters(string title, List<Cluster> clusters, int top)
    {
        if (clusters.Count == 0 || top == 0) return;
        Console.WriteLine();
        Console.WriteLine($"{title} ({Math.Min(top, clusters.Count)} of {clusters.Count})");
        var rank = 0;
        foreach (var c in clusters.Take(top))
        {
            Console.WriteLine($"{++rank,3}. {c.Count,6}  ({c.Projects} proj)  {c.Cause}");
            Console.WriteLine($"        e.g. {c.Example}");
            Console.WriteLine($"             {Flatten(c.Detail, 160)}");
        }
    }

    private static void Print(Report r, int top)
    {
        var s = r.Summary;
        Console.WriteLine($"{r.Directory}: {s.CompiledFiles}/{s.Files} files compiled ({s.DroppedForErrors} dropped for errors, {s.DroppedAsDependents} as dependents) in {(r.DurationMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)}s");
        Console.WriteLine($"{s.Total} tests, {s.Runnable} runnable, {s.Passed} passed ({Rate(s.Passed, s.Runnable)} of runnable, {Rate(s.Passed, s.Total)} of total), {s.Failed} failed, {s.TimedOut} timed out" + (s.NotDiscovered > 0 ? $", {s.NotDiscovered} not discovered" : ""));
        PrintClusters("Failure clusters", r.FailureClusters, top);
        PrintClusters("Causes blocking tests", r.BlockedClusters, top);
    }

    private static int Summarize(List<string> paths, string reportPath, int top)
    {
        var reports = new List<(string Name, Report Report)>();
        foreach (var p in paths)
        {
            if (!File.Exists(p)) return UsageError($"Report not found: {p}");
            reports.Add((Path.GetFileNameWithoutExtension(p), JsonSerializer.Deserialize<Report>(File.ReadAllText(p), Json)));
        }

        var all = reports.Select(r => r.Report.Summary).ToList();
        var total = new Summary
        {
            Files = all.Sum(s => s.Files), CompiledFiles = all.Sum(s => s.CompiledFiles),
            DroppedForErrors = all.Sum(s => s.DroppedForErrors), DroppedAsDependents = all.Sum(s => s.DroppedAsDependents),
            Total = all.Sum(s => s.Total), Runnable = all.Sum(s => s.Runnable), Passed = all.Sum(s => s.Passed),
            Failed = all.Sum(s => s.Failed), TimedOut = all.Sum(s => s.TimedOut), NotDiscovered = all.Sum(s => s.NotDiscovered)
        };

        var width = Math.Max(8, reports.Max(r => r.Name.Length) + 2);
        string Row(string name, params object[] cells) => name.PadRight(width) + string.Concat(cells.Select(c => Convert.ToString(c, CultureInfo.InvariantCulture).PadLeft(11)));
        string Line(string name, Summary s) => Row(name, $"{s.CompiledFiles}/{s.Files}", s.Total, s.Runnable, s.Passed, s.Failed, s.TimedOut, Rate(s.Passed, s.Runnable), Rate(s.Passed, s.Total));
        Console.WriteLine(Row("project", "compiled", "tests", "runnable", "passed", "failed", "timeout", "pass/run", "pass/all"));
        foreach (var (name, r) in reports) Console.WriteLine(Line(name, r.Summary));
        Console.WriteLine(Line("ALL", total));
        if (total.NotDiscovered > 0) Console.WriteLine($"{total.NotDiscovered} tests in compiled files were not discovered in the generated code");

        List<Cluster> Merge(Func<Report, List<Cluster>> pick) =>
            reports.SelectMany(r => pick(r.Report).Select(c => (r.Name, Cluster: c))).GroupBy(x => x.Cluster.Cause)
                .Select(g =>
                {
                    var best = g.OrderByDescending(x => x.Cluster.Count).First();
                    return new Cluster { Cause = g.Key, Count = g.Sum(x => x.Cluster.Count), Projects = g.Count(), Example = $"{best.Name}/{best.Cluster.Example}", Detail = best.Cluster.Detail };
                })
                .OrderByDescending(c => c.Count).ThenByDescending(c => c.Projects).ThenBy(c => c.Cause, StringComparer.Ordinal).ToList();

        var failures = Merge(r => r.FailureClusters);
        var blocked = Merge(r => r.BlockedClusters);
        PrintClusters("Top failure clusters", failures, top);
        PrintClusters("Top causes blocking tests", blocked, Math.Min(top, 10));
        if (reportPath != null)
            Save(reportPath, new { summary = total, projects = reports.ToDictionary(r => r.Name, r => r.Report.Summary), failureClusters = failures, blockedClusters = blocked });
        return 0;
    }
}
