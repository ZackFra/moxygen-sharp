using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MoxygenSharp.Moxygen;
using MoxygenSharp.Transpiler;

namespace MoxygenSharp.Cli;

/// <summary>
/// Compatibility probe. Each case is transpiled on its own, all cases are compiled in one
/// batch (dropping cases named in compiler errors), and the survivors run in a worker process
/// that is killed and resumed past any case that hangs or crashes.
/// </summary>
internal static class Probe
{
    private const string Pass = "pass";
    private const string TranspileError = "transpile-error";
    private const string CompileError = "compile-error";
    private const string RuntimeError = "runtime-error";
    private static readonly string[] Statuses = { Pass, TranspileError, CompileError, RuntimeError };
    private const string Usage = "moxygen-sharp probe <dir> [--report out.json] [--timeout seconds] [--only keys.txt] [--strict]";
    private const string Marker = "@@probe ";

    private sealed class Case
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public string Area { get; set; }
        public string Source { get; set; }
        public bool IsDirectory { get; set; }
        public string Status { get; set; }
        public string Error { get; set; }
        public long? DurationMs { get; set; }
        public List<string> Types { get; set; } = new();
        public bool Isolated { get; set; }

        public void Fail(string status, string error)
        {
            Status = status;
            Error = FirstLine(error);
        }
    }

    private sealed record Message(int Index, string Kind, string Error = null, long Ms = 0, List<string> Types = null, bool Isolated = false);

    public static int Run(string[] args)
    {
        if (args.Length >= 2 && args[1] == "--transpile-worker") return TranspileWorker(args[2], int.Parse(args[3]));
        if (args.Length >= 2 && args[1] == "--run-worker") return RunWorker(args[2], int.Parse(args[3]));

        string dir = null, report = null, only = null;
        var timeout = 10.0;
        var strict = false;
        for (var i = 1; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--report" when i + 1 < args.Length: report = args[++i]; break;
                case "--timeout" when i + 1 < args.Length:
                    if (!double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out timeout) || timeout <= 0)
                        return UsageError("--timeout must be a positive number of seconds");
                    break;
                case "--only" when i + 1 < args.Length: only = args[++i]; break;
                case "--strict": strict = true; break;
                default:
                    if (args[i].StartsWith("--") || dir != null) return UsageError($"Unexpected argument '{args[i]}'");
                    dir = args[i];
                    break;
            }
        }

        if (dir == null) return UsageError(null);
        if (!Directory.Exists(dir)) return UsageError($"Directory not found: {dir}");

        var clock = Stopwatch.StartNew();
        var root = Path.GetFullPath(dir);
        var cases = Discover(root);
        if (cases.Count == 0) return UsageError($"No probe cases found in {dir}");
        if (only != null)
        {
            // One "<area>/<case>" key per line.
            if (!File.Exists(only)) return UsageError($"File not found: {only}");
            var keys = new HashSet<string>(File.ReadAllLines(only), StringComparer.Ordinal);
            cases = cases.Where(c => keys.Contains(c.Area + "/" + c.Name)).ToList();
            for (var i = 0; i < cases.Count; i++) cases[i].Index = i;
            if (cases.Count == 0) return UsageError($"No probe cases in {dir} match {only}");
        }

        var work = Path.Combine(Path.GetTempPath(), "moxygen-probe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        var limit = TimeSpan.FromSeconds(timeout);
        try
        {
            Save(Path.Combine(work, "cases.json"), cases);
            Supervise("--transpile-worker", work, cases, limit, TranspileError, (c, m) =>
            {
                c.Types = m.Types ?? new();
                c.Isolated = m.Isolated;
            });
            var transpileMs = clock.ElapsedMilliseconds;

            var builds = 0;
            var assemblies = Compile(work, cases.Where(c => c.Status == null).ToList(), ref builds);
            var compileMs = clock.ElapsedMilliseconds - transpileMs;

            foreach (var (dll, members) in assemblies)
            {
                Save(dll + ".json", members);
                Supervise("--run-worker", dll, members, limit, RuntimeError, (c, m) =>
                {
                    c.Status = Pass;
                    c.DurationMs = m.Ms;
                });
            }

            var totalMs = clock.ElapsedMilliseconds;
            Print(cases, totalMs);
            if (report != null) WriteReport(report, dir, cases, totalMs, transpileMs, compileMs, builds, timeout);
        }
        finally
        {
            try { Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        return strict && cases.Any(c => c.Status != Pass) ? 1 : 0;
    }

    private static int UsageError(string message)
    {
        if (message != null) Console.Error.WriteLine(message);
        Console.Error.WriteLine("Usage: " + Usage);
        return 2;
    }

    // Layout: <dir>/Case.cls, <dir>/<area>/Case.cls, <dir>/<area>/<case>/*.cls.
    // A top-level subdirectory is an area when every .cls in it is a test class and it holds
    // no triggers or metadata; otherwise it is a single multi-file case.
    private static List<Case> Discover(string root)
    {
        var cases = new List<Case>();
        void Add(string area, string path, bool isDir)
        {
            var name = isDir ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
            cases.Add(new Case { Index = cases.Count, Area = area, Name = name, Source = path, IsDirectory = isDir });
        }

        void AddGroup(string area, string dir)
        {
            foreach (var file in Sorted(Directory.GetFiles(dir, "*.cls"))) Add(area, file, false);
            foreach (var sub in Sorted(Directory.GetDirectories(dir)))
                if (HasClasses(sub)) Add(area, sub, true);
        }

        foreach (var file in Sorted(Directory.GetFiles(root, "*.cls"))) Add("(root)", file, false);
        foreach (var sub in Sorted(Directory.GetDirectories(root)))
        {
            if (!HasClasses(sub)) continue;
            if (IsMultiFileCase(sub)) Add("(root)", sub, true);
            else AddGroup(Path.GetFileName(sub), sub);
        }

        return cases;
    }

    private static IEnumerable<string> Sorted(IEnumerable<string> paths) => paths.OrderBy(p => p, StringComparer.Ordinal);

    private static bool HasClasses(string dir) => Directory.EnumerateFiles(dir, "*.cls", SearchOption.AllDirectories).Any();

    private static bool IsMultiFileCase(string dir)
    {
        if (Directory.Exists(Path.Combine(dir, "classes")) || Directory.Exists(Path.Combine(dir, "objects"))) return true;
        foreach (var file in Directory.GetFiles(dir))
        {
            if (file.EndsWith(".trigger", StringComparison.OrdinalIgnoreCase)) return true;
            if (file.EndsWith(".cls", StringComparison.OrdinalIgnoreCase) &&
                !Regex.IsMatch(File.ReadAllText(file), @"@istest|\btestmethod\b", RegexOptions.IgnoreCase))
                return true;
        }

        return false;
    }

    private static string CaseDir(string work, int index) => Path.Combine(work, "c" + index);

    private static int TranspileWorker(string work, int start)
    {
        var cases = Load(Path.Combine(work, "cases.json"));
        var output = TakeStdout();
        for (var i = start; i < cases.Count; i++)
        {
            var c = cases[i];
            Send(output, new Message(i, "start"));
            try
            {
                var source = c.Source;
                if (!c.IsDirectory)
                {
                    source = Path.Combine(CaseDir(work, c.Index), "src");
                    Directory.CreateDirectory(source);
                    File.Copy(c.Source, Path.Combine(source, Path.GetFileName(c.Source)));
                }

                var generated = Path.Combine(CaseDir(work, c.Index), "gen");
                var results = ApexTranspiler.ConvertDirectory(source, generated, "UserApex", includeTests: true);
                var failure = results.FirstOrDefault(r => !r.Success);
                if (failure != null)
                {
                    Send(output, new Message(i, "fail", $"{Path.GetFileName(failure.SourcePath)}: {failure.Error}"));
                    continue;
                }

                if (results.Count == 0)
                {
                    Send(output, new Message(i, "fail", "No Apex sources were transpiled"));
                    continue;
                }

                var produced = results.Select(r => Path.GetFullPath(r.OutputPath)).ToHashSet();
                var isolated = Directory.GetFiles(generated, "*.cs").Any(f => !produced.Contains(Path.GetFullPath(f)));
                var types = results.Select(r => Path.GetFileNameWithoutExtension(r.SourcePath)).Distinct().ToList();
                Send(output, new Message(i, "ok", Types: types, Isolated: isolated));
            }
            catch (Exception ex)
            {
                Send(output, new Message(i, "fail", $"{ex.GetType().Name}: {ex.Message}"));
            }
        }

        return 0;
    }

    private static List<(string Dll, List<Case> Members)> Compile(string work, List<Case> cases, ref int builds)
    {
        var batch = new List<Case>();
        var groups = new List<List<Case>> { batch };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in cases)
        {
            // Generated triggers and metadata register globally, and type names must be unique.
            if (c.Isolated || c.Types.Any(seen.Contains))
            {
                groups.Add(new List<Case> { c });
                continue;
            }

            seen.UnionWith(c.Types);
            batch.Add(c);
        }

        var built = new List<(string, List<Case>)>();
        var compiler = Compiler.Create(work);
        foreach (var group in groups)
        {
            var dll = Path.Combine(work, $"Probe{built.Count}_{group.FirstOrDefault()?.Index}.dll");
            var survivors = CompileGroup(work, compiler, group, dll, ref builds);
            if (survivors.Count > 0) built.Add((dll, survivors));
        }

        return built;
    }

    private static List<Case> CompileGroup(string work, Compiler compiler, List<Case> group, string dll, ref int builds)
    {
        var remaining = group.ToList();
        var formatted = new HashSet<string>();
        while (remaining.Count > 0)
        {
            var files = new Dictionary<string, Case>();
            foreach (var c in remaining)
                foreach (var f in Directory.GetFiles(Path.Combine(CaseDir(work, c.Index), "gen"), "*.cs"))
                    files[Path.GetFullPath(f)] = c;

            if (builds == 0 || !formatted.IsSupersetOf(files.Keys))
            {
                ConcatenationText.ApplyToFiles(files.Keys, Check.References(), files.Keys.Where(f => !Path.GetFileName(f).StartsWith("Moxygen", StringComparison.Ordinal)));
                formatted.UnionWith(files.Keys);
            }
            builds++;
            var (ok, log) = compiler.Build(files.Keys.ToList(), dll);
            if (ok) return remaining;
            if (Regex.IsMatch(log, @"CS(0029|0266|1503|0019|0034|0121|0172|0173|0023|0020|0030)\b"))
            {
                foreach (var c in remaining)
                {
                    var gen = Path.Combine(CaseDir(work, c.Index), "gen");
                    NumericConversionRepair.ApplyToDirectory(gen, Directory.GetFiles(gen, "*.cs").Where(f => !Path.GetFileName(f).StartsWith("Moxygen", StringComparison.Ordinal)), Check.References());
                }
                (ok, log) = compiler.Build(files.Keys.ToList(), dll);
                if (ok) return remaining;
            }

            var dropped = new HashSet<Case>();
            foreach (var line in log.Split('\n'))
            {
                var m = Regex.Match(line, @"^\s*(.+?\.cs)\(\d+,\d+\):\s*error\s+(\w+):\s*(.*?)(\s+\[[^\]]+\])?\s*$");
                if (!m.Success || !files.TryGetValue(Path.GetFullPath(m.Groups[1].Value), out var c)) continue;
                if (dropped.Add(c)) c.Fail(CompileError, $"{m.Groups[2].Value}: {m.Groups[3].Value}");
            }

            if (dropped.Count == 0)
            {
                var error = log.Split('\n').FirstOrDefault(l => l.Contains("error")) ?? log;
                if (remaining.Count == 1)
                {
                    remaining[0].Fail(CompileError, error);
                    return new List<Case>();
                }

                // Unattributed failure: bisect to find the culprit.
                var half = remaining.Count / 2;
                var left = CompileGroup(work, compiler, remaining.Take(half).ToList(), dll, ref builds);
                var right = CompileGroup(work, compiler, remaining.Skip(half).ToList(), dll, ref builds);
                var next = left.Concat(right).ToList();
                if (next.Count == remaining.Count)
                    throw new InvalidOperationException("Batch compilation failed: " + log);
                remaining = next;
                continue;
            }

            remaining = remaining.Where(c => !dropped.Contains(c)).ToList();
        }

        return remaining;
    }

    private sealed class Compiler
    {
        private string work, csc;
        private List<string> references;
        private static readonly string[] Libraries =
        {
            typeof(Apex.System.SObject).Assembly.Location,
            typeof(MoxygenBootstrap).Assembly.Location,
            typeof(NUnit.Framework.TestAttribute).Assembly.Location
        };

        public static Compiler Create(string work)
        {
            var compiler = new Compiler { work = work };
            // <dotnet>/shared/Microsoft.NETCore.App/<version>/
            var dotnetRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location), "..", "..", ".."));
            compiler.csc = Newest(Path.Combine(dotnetRoot, "sdk"), d => File.Exists(Path.Combine(d, "Roslyn", "bincore", "csc.dll")));
            var pack = Newest(Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref"), d => Directory.Exists(Path.Combine(d, "ref", "net10.0")));
            if (compiler.csc != null && pack != null)
            {
                compiler.csc = Path.Combine(compiler.csc, "Roslyn", "bincore", "csc.dll");
                compiler.references = Directory.GetFiles(Path.Combine(pack, "ref", "net10.0"), "*.dll").Concat(Libraries).ToList();
            }
            else
            {
                compiler.csc = null;
            }

            return compiler;
        }

        private static string Newest(string dir, Func<string, bool> accept) =>
            Directory.Exists(dir)
                ? Directory.GetDirectories(dir).Where(accept)
                    .OrderByDescending(d => Version.TryParse(Path.GetFileName(d).Split('-')[0], out var v) ? v : new Version())
                    .FirstOrDefault()
                : null;

        public (bool Ok, string Log) Build(List<string> files, string dll)
        {
            if (File.Exists(dll)) File.Delete(dll);
            ProcessStartInfo start;
            if (csc != null)
            {
                var rsp = Path.Combine(work, "csc.rsp");
                var lines = new List<string> { "-nologo", "-noconfig", "-nostdlib+", "-target:library", "-langversion:13", "-debug:embedded", "-warn:0", "-preferreduilang:en-US", $"-out:\"{dll}\"" };
                lines.AddRange(references.Select(r => $"-r:\"{r}\""));
                lines.AddRange(files.Select(f => $"\"{f}\""));
                File.WriteAllLines(rsp, lines);
                start = Dotnet("exec", csc, "-noconfig", "@" + rsp);
            }
            else
            {
                var project = Path.Combine(work, "build");
                Directory.CreateDirectory(project);
                var items = string.Concat(files.Select(f => $"<Compile Include=\"{f}\" />")) +
                            string.Concat(Libraries.Select(l => $"<Reference Include=\"{Path.GetFileNameWithoutExtension(l)}\"><HintPath>{l}</HintPath></Reference>"));
                var csproj = Path.Combine(project, "Probe.csproj");
                File.WriteAllText(csproj, $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework><LangVersion>13</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><AssemblyName>{Path.GetFileNameWithoutExtension(dll)}</AssemblyName><OutputPath>{work}/</OutputPath><AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath></PropertyGroup><ItemGroup>{items}</ItemGroup></Project>");
                start = Dotnet("build", csproj, "--nologo", "-nodeReuse:false");
            }

            using var process = Process.Start(start);
            var stderr = process.StandardError.ReadToEndAsync();
            var stdout = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return (process.ExitCode == 0 && File.Exists(dll), stdout + "\n" + stderr.Result);
        }
    }

    private static ProcessStartInfo Dotnet(params string[] args)
    {
        var host = Environment.ProcessPath;
        var exe = host != null && Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase) ? host : "dotnet";
        var start = new ProcessStartInfo(exe) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in args) start.ArgumentList.Add(a);
        return start;
    }

    private static void Supervise(string mode, string target, List<Case> cases, TimeSpan limit, string failure, Action<Case, Message> onOk)
    {
        var next = 0;
        while (next < cases.Count)
        {
            var start = Dotnet("exec", typeof(Probe).Assembly.Location, "probe", mode, target, next.ToString(CultureInfo.InvariantCulture));
            using var process = Process.Start(start);
            var stderr = process.StandardError.ReadToEndAsync();
            var started = false;
            while (true)
            {
                var read = process.StandardOutput.ReadLineAsync();
                // Allow extra time for worker startup and runtime bootstrap.
                var wait = started ? limit : limit + TimeSpan.FromSeconds(60);
                if (!read.Wait(wait))
                {
                    process.Kill(true);
                    process.WaitForExit();
                    if (!started) throw new TimeoutException($"Probe worker {mode} did not start");
                    cases[next++].Fail(failure, $"Timed out after {limit.TotalSeconds.ToString(CultureInfo.InvariantCulture)}s");
                    break;
                }

                var line = read.Result;
                if (line == null)
                {
                    process.WaitForExit();
                    if (next >= cases.Count) break;
                    var detail = stderr.Result.Split('\n').FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))?.Trim();
                    var error = $"Worker exited with code {process.ExitCode}" + (detail != null ? $": {detail}" : "");
                    if (!started) throw new InvalidOperationException(error);
                    cases[next++].Fail(failure, error);
                    break;
                }

                if (!line.StartsWith(Marker)) continue;
                var message = JsonSerializer.Deserialize<Message>(line.Substring(Marker.Length));
                var c = cases[message.Index];
                switch (message.Kind)
                {
                    case "start": started = true; next = message.Index; break;
                    case "ok": onOk(c, message); next = message.Index + 1; break;
                    default: c.Fail(failure, Flatten(message.Error)); if (failure == RuntimeError) c.DurationMs = message.Ms; next = message.Index + 1; break;
                }
            }
        }
    }

    private static int RunWorker(string dll, int start)
    {
        var cases = Load(dll + ".json");
        var output = TakeStdout();
        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(dll);
        System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        MoxygenBootstrap.Reset();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        for (var i = start; i < cases.Count; i++)
        {
            Send(output, new Message(i, "start"));
            var clock = Stopwatch.StartNew();
            string error = null;
            var ran = 0;
            foreach (var name in cases[i].Types)
            {
                var type = assembly.GetType("UserApex." + name, false, true);
                if (type?.GetCustomAttribute<Apex.ApexSharp.NUnit.TestFixtureAttribute>() == null) continue;
                var methods = type.GetMethods(flags);
                var setups = methods.Where(m => m.GetCustomAttribute<NUnit.Framework.SetUpAttribute>() != null).ToList();
                foreach (var method in methods.Where(m => m.GetCustomAttribute<Apex.ApexSharp.NUnit.TestAttribute>() != null).OrderBy(m => m.Name, StringComparer.Ordinal))
                {
                    ran++;
                    try
                    {
                        MoxygenBootstrap.Reset();
                        object instance = method.IsStatic ? null : Activator.CreateInstance(type, true);
                        foreach (var setup in setups)
                            setup.Invoke(setup.IsStatic ? null : instance ?? Activator.CreateInstance(type, true), null);
                        method.Invoke(instance, null);
                    }
                    catch (Exception ex)
                    {
                        var inner = ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                        inner = Apex.System.Wide10MCompat.Reported(inner);
                        error = $"{method.Name}: {inner.GetType().Name}: {Flatten(Describe(inner))}";
                        break;
                    }
                }

                if (error != null) break;
            }

            if (ran == 0) error = "No @IsTest methods found";
            Send(output, new Message(i, error == null ? "ok" : "fail", error, clock.ElapsedMilliseconds));
        }

        return 0;
    }

    private static TextWriter TakeStdout()
    {
        var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
        Console.SetOut(TextWriter.Null);
        return output;
    }

    private static void Send(TextWriter output, Message message) => output.WriteLine(Marker + JsonSerializer.Serialize(message));

    private static void Save(string path, List<Case> cases) => File.WriteAllText(path, JsonSerializer.Serialize(cases));

    private static List<Case> Load(string path) => JsonSerializer.Deserialize<List<Case>>(File.ReadAllText(path));

    private static string Describe(Exception ex)
    {
        var text = string.IsNullOrWhiteSpace(ex.Message) ? "(empty message)" : ex.Message;
        return ex.InnerException == null ? text : $"{text} ({ex.InnerException.GetType().Name}: {ex.InnerException.Message})";
    }

    // Assertion messages often span several lines, so keep them on one line.
    private static string Flatten(string text)
    {
        var flat = Regex.Replace(text ?? "", @"\s+", " ").Trim();
        return flat.Length > 400 ? flat.Substring(0, 400) + "..." : flat;
    }

    private static string FirstLine(string text) =>
        (text ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? "(no message)";

    private static Dictionary<string, int> Counts(IEnumerable<Case> cases)
    {
        var list = cases.ToList();
        var counts = new Dictionary<string, int> { ["total"] = list.Count };
        foreach (var s in Statuses) counts[s] = list.Count(c => c.Status == s);
        return counts;
    }

    private static void Print(List<Case> cases, long totalMs)
    {
        string Row(string area, List<Case> list)
        {
            var n = Counts(list);
            var rate = (100.0 * n[Pass] / n["total"]).ToString("0.0", CultureInfo.InvariantCulture) + "%";
            return $"{area,-16}{n["total"],7}{n[Pass],7}{n[TranspileError],11}{n[CompileError],9}{n[RuntimeError],9}{rate,8}";
        }

        Console.WriteLine($"{"area",-16}{"total",7}{"pass",7}{"transpile",11}{"compile",9}{"runtime",9}{"rate",8}");
        foreach (var g in cases.GroupBy(c => c.Area)) Console.WriteLine(Row(g.Key, g.ToList()));
        Console.WriteLine(Row("ALL", cases));
        Console.WriteLine();
        foreach (var c in cases.Where(c => c.Status != Pass))
            Console.WriteLine($"[{c.Status}] {c.Area}/{c.Name}: {c.Error}");
        Console.WriteLine();
        Console.WriteLine($"{cases.Count(c => c.Status == Pass)}/{cases.Count} passed in {(totalMs / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)}s");
    }

    private static void WriteReport(string path, string dir, List<Case> cases, long totalMs, long transpileMs, long compileMs, int builds, double timeout)
    {
        var report = new
        {
            directory = dir,
            timeoutSeconds = timeout,
            durationMs = totalMs,
            transpileMs,
            compileMs,
            runMs = totalMs - transpileMs - compileMs,
            builds,
            passRate = Math.Round((double)cases.Count(c => c.Status == Pass) / cases.Count, 4),
            summary = Counts(cases),
            areas = cases.GroupBy(c => c.Area).ToDictionary(g => g.Key, g => Counts(g)),
            cases = cases.Select(c => new { area = c.Area, name = c.Name, status = c.Status, error = c.Error, durationMs = c.DurationMs })
        };
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        }) + "\n");
    }
}
