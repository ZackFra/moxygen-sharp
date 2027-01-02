using System.Diagnostics;
using System.Text.Json;
using MoxygenSharp.Transpiler;

namespace MoxygenSharp.Cli;

/// <summary>
/// Transpiles in a child process. When one file makes no progress within the limit, that file
/// is left out of a mirrored copy of the project and transpilation starts again.
/// </summary>
internal static class CheckRunTranspile
{
    public static int Worker(string source, string generated, string output)
    {
        Console.SetOut(TextWriter.Null);
        IReadOnlyList<TranspileResult> results;
        try { results = ApexTranspiler.ConvertDirectory(source, generated, "UserApex", includeTests: true); }
        catch (Exception) { results = Check.TranspileIndividually(source, generated); }
        File.WriteAllText(output, JsonSerializer.Serialize(results));
        return 0;
    }

    public static IReadOnlyList<TranspileResult> Run(string root, string work, string generated, TimeSpan limit)
    {
        Directory.CreateDirectory(work);
        var files = PackageDirectories.Files(root).ToArray();
        var packageRoots = PackageDirectories.Resolve(root).Select(Path.GetFullPath).ToList();
        var top = packageRoots.Append(root).Aggregate((a, b) =>
        {
            while (Path.GetRelativePath(a, b).StartsWith("..")) a = Path.GetDirectoryName(a);
            return a;
        });
        var ordered = files.Where(f => Is(f, ".cls")).OrderBy(f => f).Concat(files.Where(f => Is(f, ".trigger")).OrderBy(f => f)).ToList();
        var skipped = new HashSet<string>();
        var source = root;
        while (true)
        {
            if (Directory.Exists(generated)) Directory.Delete(generated, true);
            var output = Path.Combine(work, "transpiled.json");
            File.Delete(output);
            using (var process = Start(source, generated, output, source == root ? null : packageRoots.Select(r => Path.Combine(Path.Combine(work, "mirror"), Path.GetRelativePath(top, r))).ToList()))
            {
                var clock = Stopwatch.StartNew();
                var seen = -1;
                var done = false;
                while (!(done = process.WaitForExit(500)))
                {
                    var count = Directory.Exists(generated) ? Directory.GetFiles(generated, "*.cs").Length : 0;
                    if (count != seen) { seen = count; clock.Restart(); }
                    // Project-wide post-processing after the last file gets longer.
                    var allowed = count > 0 && count >= ordered.Count - skipped.Count ? limit * 4 : limit;
                    if (clock.Elapsed > allowed) break;
                }

                if (done)
                {
                    if (!File.Exists(output)) throw new InvalidOperationException($"Transpiler exited with code {process.ExitCode}: {process.StandardError.ReadToEnd()}");
                    var results = JsonSerializer.Deserialize<List<TranspileResult>>(File.ReadAllText(output))
                        .Select(r => new TranspileResult { SourcePath = source == root ? r.SourcePath : Path.GetFullPath(Path.Combine(top, Path.GetRelativePath(Path.Combine(work, "mirror"), r.SourcePath))), OutputPath = r.OutputPath, Success = r.Success, Error = r.Error })
                        .ToList();
                    results.AddRange(skipped.Select(f => new TranspileResult
                    {
                        SourcePath = f, OutputPath = Path.Combine(generated, Path.GetFileNameWithoutExtension(f) + ".cs"),
                        Success = false, Error = "Transpilation timed out"
                    }));
                    return results;
                }
                process.Kill(true);
                process.WaitForExit();
            }

            var remaining = ordered.Where(f => !skipped.Contains(f)).ToList();
            var last = remaining.FindLastIndex(f => File.Exists(Path.Combine(generated, Path.GetFileNameWithoutExtension(f) + ".cs")));
            var culprit = remaining.Skip(last + 1).Take(5).FirstOrDefault(f => Hangs(f, work, limit));
            if (culprit == null) throw new TimeoutException($"Transpilation made no progress for {limit.TotalSeconds}s");
            skipped.Add(culprit);

            var mirror = Path.Combine(work, "mirror");
            source = Path.GetFullPath(Path.Combine(mirror, Path.GetRelativePath(top, root)));
            if (Directory.Exists(mirror)) Directory.Delete(mirror, true);
            Directory.CreateDirectory(source);
            foreach (var r in packageRoots) Directory.CreateDirectory(Path.Combine(mirror, Path.GetRelativePath(top, r)));
            foreach (var f in files.Where(f => !skipped.Contains(f)))
            {
                var target = Path.Combine(mirror, Path.GetRelativePath(top, f));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(f, target);
            }
        }
    }

    private static bool Is(string path, string ext) => path.EndsWith(ext, StringComparison.OrdinalIgnoreCase);

    /// <summary>Confirms that a file hangs on its own, since earlier files may simply have failed.</summary>
    private static bool Hangs(string file, string work, TimeSpan limit)
    {
        var dir = Path.Combine(work, "probe");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var input = Path.Combine(dir, "in");
        Directory.CreateDirectory(input);
        File.Copy(file, Path.Combine(input, Path.GetFileName(file)));
        using var process = Start(input, Path.Combine(dir, "out"), Path.Combine(dir, "result.json"), new());
        if (process.WaitForExit(limit)) return false;
        process.Kill(true);
        process.WaitForExit();
        return true;
    }

    private static Process Start(string source, string generated, string output, List<string> isolated)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[] { "exec", typeof(CheckRunTranspile).Assembly.Location, "check-run", "--transpile-worker", source, generated, output })
            start.ArgumentList.Add(a);
        if (isolated != null)
        {
            start.Environment[PackageDirectories.OnlyVariable] = "1";
            start.Environment[PackageDirectories.ExtraVariable] = string.Join(Path.PathSeparator, isolated);
        }
        var process = Process.Start(start);
        process.StandardOutput.ReadToEndAsync();
        return process;
    }
}
