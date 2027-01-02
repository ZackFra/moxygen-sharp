using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Embeds flow metadata in the generated assembly and generates the
// Flow.Interview.<Name> classes. The runtime parses the XML on first use.
public static class FlowSupport
{
    private static readonly Regex InvocableArguments = new(
        @"@\s*(InvocableMethod|InvocableVariable)\s*\((?:'(?:\\.|[^'\\])*'|[^)'])*\)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex CastBeforeCall = new(
        @"\(([\w.]+(?:<[\w.,\s<>]+>)?\??)\)\s*(\w+(?:\.\w+)*)\.getVariableValue\s*\(",
        RegexOptions.Compiled);

    // Invocable annotation modifiers only describe the action in Flow Builder.
    public static string Preprocess(string apex) =>
        apex != null && apex.Contains("Invocable", StringComparison.OrdinalIgnoreCase)
            ? InvocableArguments.Replace(apex, m => string.Equals(m.Groups[1].Value, "InvocableMethod", StringComparison.OrdinalIgnoreCase) ? "@InvocableMethod" : "@InvocableVariable")
            : apex;

    // Flow numbers are decimals and collections are untyped internally, so
    // casts of getVariableValue convert to the requested Apex type.
    public static string Postprocess(string code)
    {
        if (code != null && code.Contains("Interview.", StringComparison.Ordinal))
        {
            code = SourceScanner.Apply(code, Regex.Matches(SourceScanner.Mask(code, true), @"(?<![\w.])(?:(?:global::)?Apex\.System\.)?Flow\.Interview\.(?!createInterview\b|CreateInterview\b)(\w+)").Select(m => (m.Index, m.Length, "global::MoxygenFlowInterviews.@" + m.Groups[1].Value)).ToList());
        }

        if (code == null || !code.Contains("getVariableValue", StringComparison.Ordinal))
        {
            return code;
        }

        code = Regex.Replace(code, @"(?<![\w.])(decimal|int|long|double|bool)\s+(\w+)\s*=\s*\(\1\)\s*(\w+(?:\.\w+)*\.getVariableValue\s*\()", "$1? $2 = ($1)$3");
        return Rewrite(code, CastBeforeCall, m => "Apex.System.FlowRuntime.Cast<" + m.Groups[1].Value + ">(" + m.Groups[2].Value + ".getVariableValue(", "");
    }

    private static string Rewrite(string code, Regex pattern, Func<Match, string> head, string tail)
    {
        foreach (Match match in pattern.Matches(code).Cast<Match>().Reverse())
        {
            var end = match.Index + match.Length;
            var depth = 1;
            while (end < code.Length && depth > 0)
            {
                if (code[end] == '(') depth++;
                else if (code[end] == ')') depth--;
                end++;
            }

            if (depth == 0)
            {
                code = code.Substring(0, match.Index) + head(match) + code.Substring(match.Index + match.Length, end - match.Index - match.Length) + ")" + tail + code.Substring(end);
            }
        }

        return code;
    }

    public static string Emit(IEnumerable<string> roots, IEnumerable<string> generated = null)
    {
        var files = roots.Where(Directory.Exists)
            .SelectMany(root => Directory.GetFiles(root, "*.flow-meta.xml", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(root, "*.flow", SearchOption.AllDirectories)))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase);

        var calls = new StringBuilder();
        var classes = new StringBuilder();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!string.Equals(new FileInfo(file).Directory?.Name, "flows", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var root = MetadataXml.Load(file).Root;
            if (root == null || root.Name.LocalName != "Flow")
            {
                continue;
            }

            var fileName = Path.GetFileName(file);
            var name = fileName.Substring(0, fileName.LastIndexOf(".flow", StringComparison.OrdinalIgnoreCase));
            name = Regex.Replace(name, @"-\d+$", string.Empty);
            Wide8ACompat.ActivateVersion(file, fileName, name, root);
            calls.AppendLine("        FlowRuntime.Register(" + Quote(name) + ", " + Quote(root.ToString(SaveOptions.DisableFormatting)) + ");");
            if (seen.Add(name) && Regex.IsMatch(name, @"^[A-Za-z_]\w*$") && name != "Interview")
            {
                classes.AppendLine("    public class @" + name + " : Flow.Interview");
                classes.AppendLine("    {");
                classes.AppendLine("        public @" + name + "(Map<string, object> inputs) : base(" + Quote(name) + ", inputs) { }");
                classes.AppendLine("    }");
            }
        }

        // Flows referenced without metadata still get a type; constructing one throws TypeException.
        foreach (var file in generated ?? Enumerable.Empty<string>())
        {
            var code = File.ReadAllText(file);
            if (!code.Contains("MoxygenFlowInterviews.@", StringComparison.Ordinal)) continue;
            foreach (Match use in Regex.Matches(code, @"global::MoxygenFlowInterviews\.@(\w+)"))
            {
                var name = use.Groups[1].Value;
                if (!seen.Add(name)) continue;
                classes.AppendLine("    [MissingFlow] public class @" + name + " : Flow.Interview");
                classes.AppendLine("    {");
                classes.AppendLine("        public @" + name + "(Map<string, object> inputs) : base(" + Quote(name) + ", inputs) { }");
                classes.AppendLine("    }");
            }
        }

        if (calls.Length == 0 && classes.Length == 0)
        {
            return null;
        }

        return "using System.Runtime.CompilerServices;\nusing Apex.System;\n\n" +
            "internal static class MoxygenFlowRegistration\n{\n" +
            "    [ModuleInitializer]\n    internal static void Register()\n    {\n" +
            calls + "    }\n}\n\n" +
            "public static class MoxygenFlowInterviews\n{\n" + classes + "}\n";
    }

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
}
