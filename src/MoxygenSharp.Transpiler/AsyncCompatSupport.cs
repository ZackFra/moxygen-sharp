using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class AsyncCompatSupport
{
    private static readonly Regex Qualifier = new(@"(?<![\w\.])System\s*\.\s*(AsyncOptions|QueueableDuplicateSignature|DuplicateMessageException)\b");
    private static readonly Regex Header = new(@"\bclass\s+(?<name>\w+)\s*:\s*(?<bases>[^{]+?)(?=\s*\{)");
    private static readonly Regex IteratorBase = new(@"^(?:global::)?(?:Apex\.System\.)?Iterator<");
    private static readonly Regex Member = new(@"(?m)(?<=^|[;{}\s])public\s+(?<type>[\w<>\[\],\.\? ]+?)\s+(?<name>hasNext|next)\s*\(\s*\)");

    [ThreadStatic] public static Dictionary<string, string> IteratorInterfaces;

    public static string Preprocess(string apex, string ns)
    {
        if (ns == "Moxygen" || apex == null || !Qualifier.IsMatch(apex)) return apex;
        var edits = Qualifier.Matches(SourceScanner.Mask(apex, false)).Select(m => (m.Index, m.Length, m.Groups[1].Value)).ToList();
        return SourceScanner.Apply(apex, edits);
    }

    // Iterator<T> is a class in the runtime, so implementers derive from it and override its members.
    public static void Apply(string dir, string ns)
    {
        if (ns == "Moxygen") return;
        var sources = Directory.GetFiles(dir, "*.cs").ToDictionary(f => f, File.ReadAllText);
        IteratorInterfaces = new();
        if (!sources.Values.Any(s => s.Contains("Iterator<"))) return;
        // A C# interface cannot extend the Iterator class: its members move into the interface
        // and its implementers derive from Iterator directly.
        var extending = new Dictionary<string, string>();
        var ifaceRx = new Regex(@"\binterface\s+(?<name>\w+)\s*:\s*(?<bases>[^{]+?)(?=\s*\{)");
        foreach (var file in sources.Keys.ToList())
        {
            var code = sources[file];
            if (!code.Contains("Iterator<")) continue;
            var masked = SourceScanner.Mask(code, true);
            var edits = new List<(int, int, string)>();
            foreach (Match header in ifaceRx.Matches(masked))
            {
                var bases = SourceScanner.SplitArgs(header.Groups["bases"].Value, true);
                var iterator = bases.FirstOrDefault(b => IteratorBase.IsMatch(b));
                if (iterator == null) continue;
                var open = masked.IndexOf('{', header.Index + header.Length);
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                extending[header.Groups["name"].Value] = iterator;
                bases.Remove(iterator);
                var colon = masked.IndexOf(':', header.Index);
                edits.Add((colon, open - colon, bases.Count > 0 ? ": " + string.Join(", ", bases) + " " : " "));
                var body = masked.Substring(open, close - open);
                var add = "";
                if (!Regex.IsMatch(body, @"\bhasNext\s*\(")) add += " bool hasNext();";
                if (!Regex.IsMatch(body, @"\bnext\s*\(")) add += " " + iterator.Substring(iterator.IndexOf('<') + 1).TrimEnd('>') + " next();";
                if (add.Length > 0) edits.Add((open + 1, 0, add));
            }

            if (edits.Count > 0) File.WriteAllText(file, sources[file] = SourceScanner.Apply(code, edits));
        }

        if (extending.Count > 0)
            foreach (var file in sources.Keys.ToList())
            {
                var code = sources[file];
                if (!extending.Keys.Any(code.Contains)) continue;
                var masked = SourceScanner.Mask(code, true);
                var edits = new List<(int, int, string)>();
                foreach (Match header in Header.Matches(masked))
                {
                    var group = header.Groups["bases"];
                    var bases = SourceScanner.SplitArgs(group.Value, true);
                    if (bases.Any(b => IteratorBase.IsMatch(b))) continue;
                    var hit = bases.Select(b => b.Substring(b.LastIndexOf('.') + 1)).FirstOrDefault(extending.ContainsKey);
                    if (hit != null) edits.Add((group.Index + group.Length, 0, ", " + extending[hit]));
                }

                if (edits.Count > 0) File.WriteAllText(file, sources[file] = SourceScanner.Apply(code, edits));
            }

        IteratorInterfaces = extending;

        var classes = sources.Values.SelectMany(s => Regex.Matches(s, @"\bclass\s+(\w+)").Select(m => m.Groups[1].Value)).ToHashSet();
        foreach (var (file, code) in sources)
        {
            if (!code.Contains("Iterator<")) continue;
            var masked = SourceScanner.Mask(code, true);
            var edits = new List<(int, int, string)>();
            foreach (Match header in Header.Matches(masked))
            {
                var group = header.Groups["bases"];
                var bases = SourceScanner.SplitArgs(group.Value, true);
                var iterator = bases.FirstOrDefault(b => IteratorBase.IsMatch(b));
                if (iterator == null) continue;
                var open = masked.IndexOf('{', header.Index + header.Length);
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                bases.Remove(iterator);
                var derived = bases.Count > 0 && classes.Contains(bases[0]);
                if (derived)
                {
                    var name = header.Groups["name"].Value;
                    edits.Add((open + 1, 0, $" public static implicit operator {iterator}({name} source) => source == null ? null : new CustomIterator<{iterator.Substring(iterator.IndexOf('<') + 1)}(source.hasNext, source.next); "));
                }
                else
                {
                    bases.Insert(0, iterator);
                    var depth = 0;
                    var at = open;
                    foreach (Match m in Member.Matches(masked.Substring(0, close), open))
                    {
                        for (; at < m.Index; at++) depth += masked[at] == '{' ? 1 : masked[at] == '}' ? -1 : 0;
                        var type = m.Groups["type"].Value;
                        if (depth != 1 || Regex.IsMatch(type, @"\b(override|static|abstract)\b")) continue;
                        type = Regex.Replace(type, @"\b(virtual|new)\s+", "");
                        edits.Add((m.Index, m.Length, $"public override {type} {m.Groups["name"].Value}()"));
                    }
                }

                edits.Add((group.Index, group.Length, string.Join(", ", bases)));
            }

            if (edits.Count > 0) File.WriteAllText(file, SourceScanner.Apply(code, edits));
        }
    }

    // Embeds static resources so Test.loadData finds them wherever the assembly runs.
    public static string EmitResources(IEnumerable<string> roots, IEnumerable<string> sources)
    {
        var calls = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var load = sources.Any(s => s.Contains("loadData", StringComparison.OrdinalIgnoreCase));
        if (sources.Any(s => s.Contains("forResource", StringComparison.OrdinalIgnoreCase)))
            foreach (var folder in roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateDirectories(r, "staticresources", SearchOption.AllDirectories)))
                foreach (var entry in Directory.EnumerateFileSystemEntries(folder))
                {
                    var leaf = Path.GetFileName(entry);
                    var resource = leaf.EndsWith(".resource-meta.xml") ? leaf[..^18] : Directory.Exists(entry) ? leaf : Path.GetFileNameWithoutExtension(entry);
                    calls.AppendLine($"        Wide17CCompat.RegisterResource({DescribeMetadataSupport.Literal(resource)});");
                }
        if (load)
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var folder in Directory.EnumerateDirectories(root, "staticresources", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                foreach (var file in Directory.GetFiles(folder).OrderBy(f => f, StringComparer.Ordinal))
                {
                    var ext = Path.GetExtension(file).ToLowerInvariant();
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (ext is not (".csv" or ".resource" or ".txt" or "")) calls.Append(Wide23DSupport.RefusedResource(file, name, ext));
                    if (ext is not (".csv" or ".resource" or ".txt" or "") || new FileInfo(file).Length > 5_000_000 || !seen.Add(name)) continue;
                    var data = Convert.ToBase64String(Encoding.UTF8.GetBytes(File.ReadAllText(file)));
                    calls.AppendLine($"        StaticDataLoader.Register(\"{name}\", global::System.Text.Encoding.UTF8.GetString(global::System.Convert.FromBase64String(\"{data}\")));");
                }
            }
        }

        return calls.Length == 0 ? null :
            "using System.Runtime.CompilerServices;\nusing Apex.System;\n\ninternal static class MoxygenStaticResourceRegistration\n{\n" +
            "    [ModuleInitializer]\n    internal static void Register()\n    {\n" + calls + "    }\n}\n";
    }
}
