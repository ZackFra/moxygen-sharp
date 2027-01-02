using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Custom Visualforce components used from Apex as Component.<Name>.
internal static class ComponentSupport
{
    public const string FileName = "MoxygenComponents.cs";
    private const string Prefix = "MxComponent_";
    private static readonly Regex Use = new(@"(?<![\w.])Component\s*\.\s*(?:c\s*\.\s*)?(?<n>[A-Za-z_]\w*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    [ThreadStatic] private static Dictionary<string, List<(string Name, string Type)>> components;

    public static void Begin(IEnumerable<string> roots, string ns)
    {
        components = null;
        if (ns == "Moxygen") return;
        foreach (var root in roots.Where(Directory.Exists))
            foreach (var file in Directory.EnumerateFiles(root, "*.component", SearchOption.AllDirectories))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                if (!Regex.IsMatch(name, @"^[A-Za-z_]\w*$")) continue;
                components ??= new(StringComparer.OrdinalIgnoreCase);
                var attrs = new List<(string, string)>();
                foreach (Match a in Regex.Matches(File.ReadAllText(file), @"<apex:attribute\b[^>]*>", RegexOptions.IgnoreCase))
                {
                    var n = Regex.Match(a.Value, @"\bname\s*=\s*[""'](\w+)[""']", RegexOptions.IgnoreCase).Groups[1].Value;
                    var t = Regex.Match(a.Value, @"\btype\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase).Groups[1].Value;
                    if (n.Length > 0 && !attrs.Any(x => x.Item1.Equals(n, StringComparison.OrdinalIgnoreCase))) attrs.Add((n, t));
                }
                components.TryAdd(name, attrs);
            }
    }

    public static string Rewrite(string apex)
    {
        if (components == null || apex.IndexOf("component", StringComparison.OrdinalIgnoreCase) < 0) return apex;
        var edits = new List<(int, int, string)>();
        foreach (Match m in Use.Matches(SourceScanner.Mask(apex, false)))
        {
            var name = components.Keys.FirstOrDefault(k => k.Equals(m.Groups["n"].Value, StringComparison.OrdinalIgnoreCase));
            if (name != null) edits.Add((m.Index, m.Length, Prefix + name));
        }
        return SourceScanner.Apply(apex, edits);
    }

    private static string Clr(string type) => type.Trim().ToLowerInvariant() switch
    {
        "string" => "string",
        "boolean" => "bool",
        "integer" => "int?",
        "long" => "long?",
        "double" => "double?",
        "decimal" => "decimal?",
        "id" => "global::Apex.System.ID",
        "date" => "global::Apex.System.Date",
        "datetime" => "global::Apex.System.Datetime",
        _ => "object"
    };

    public static string Emit(string ns)
    {
        if (components == null) return null;
        var sb = new StringBuilder($"namespace {ns};\n\n");
        foreach (var (name, attrs) in components)
        {
            sb.AppendLine($"public class {Prefix}{name} : global::Apex.System.ApexPages.Component\n{{");
            foreach (var (n, t) in attrs)
            {
                var hide = n is "id" or "rendered" or "childComponents" or "facets" or "expressions" ? "new " : "";
                sb.AppendLine($"    public {hide}{Clr(t)} @{n} {{ get; set; }}");
            }
            sb.AppendLine("}");
        }
        components = null;
        return sb.ToString();
    }
}
