using System.Text.Json;

namespace MoxygenSharp.Transpiler;

// Resolves the source directories of an sfdx project. Given the project root or one of its
// package directories, every package directory declared in sfdx-project.json is included.
public static class PackageDirectories
{
    // Environment variables carry these choices into transpiler worker processes.
    public const string ExtraVariable = "MOXYGEN_EXTRA_DIRS";
    public const string OnlyVariable = "MOXYGEN_ONLY_DIR";

    public static IReadOnlyList<string> Resolve(string dir)
    {
        var full = Normalize(dir);
        var result = new List<string>();
        var declared = Environment.GetEnvironmentVariable(OnlyVariable) == "1" ? null : Declared(full);
        if (declared != null && declared.Root == full) result.AddRange(declared.Dirs);
        else
        {
            result.Add(dir);
            if (declared != null && declared.Dirs.Contains(full)) result.AddRange(declared.Dirs);
        }

        foreach (var extra in (Environment.GetEnvironmentVariable(ExtraVariable) ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Directory.Exists(extra)) throw new DirectoryNotFoundException("Extra source directory not found: " + extra);
            result.Add(Normalize(extra));
        }

        if (result.Count == 1) return result;
        // Keep the first occurrence and drop directories nested in another one.
        var kept = new List<string>();
        foreach (var d in result)
        {
            var n = Normalize(d);
            if (kept.Any(k => Inside(n, Normalize(k)))) continue;
            if (result.Any(o => Normalize(o) != n && Inside(n, Normalize(o)))) continue;
            kept.Add(d);
        }
        return kept;
    }

    public static IEnumerable<string> Files(string dir) =>
        Resolve(dir).SelectMany(d => Directory.GetFiles(d, "*", SearchOption.AllDirectories));

    private sealed record Project(string Root, List<string> Dirs);

    private static Project Declared(string full)
    {
        for (var d = new DirectoryInfo(full); d != null; d = d.Parent)
        {
            var file = Path.Combine(d.FullName, "sfdx-project.json");
            if (!File.Exists(file)) continue;
            var root = Normalize(d.FullName);
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
                if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("packageDirectories", out var list) || list.ValueKind != JsonValueKind.Array) return null;
                var dirs = new List<string>();
                foreach (var entry in list.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.Object || !entry.TryGetProperty("path", out var p) || p.ValueKind != JsonValueKind.String) continue;
                    var path = Normalize(Path.Combine(root, p.GetString().Replace('\\', '/')));
                    if (Inside(path, root) && Directory.Exists(path) && !dirs.Contains(path)) dirs.Add(path);
                }
                if (dirs.Count > 0)
                    foreach (var entry in list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object))
                        foreach (var extra in Wide4ECompat.UnpackagedPaths(entry))
                        {
                            var path = Normalize(Path.Combine(root, extra.Replace('\\', '/')));
                            if (path != root && Inside(path, root) && Directory.Exists(path) && !dirs.Contains(path)) dirs.Add(path);
                        }
                return dirs.Count == 0 ? null : new Project(root, dirs);
            }
            catch (JsonException) { return null; }
        }
        return null;
    }

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static bool Inside(string path, string parent) =>
        path == parent || path.StartsWith(parent.EndsWith(Path.DirectorySeparatorChar) ? parent : parent + Path.DirectorySeparatorChar, StringComparison.Ordinal);
}
