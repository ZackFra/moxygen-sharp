using System.Text;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

public static class ValidationRuleSupport
{
    private const string Suffix = ".validationRule-meta.xml";

    public static string Emit(IEnumerable<string> roots)
    {
        var files = roots.Where(Directory.Exists)
            .SelectMany(root => Directory.GetFiles(root, "*" + Suffix, SearchOption.AllDirectories))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var calls = new StringBuilder();
        foreach (var file in files)
        {
            var folder = new FileInfo(file).Directory;
            if (folder?.Parent == null || !string.Equals(folder.Name, "validationRules", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var root = MetadataXml.Load(file).Root;
            if (root == null)
            {
                continue;
            }

            var ns = root.Name.Namespace;
            string Read(string element) => root.Element(ns + element)?.Value;
            var fileName = Path.GetFileName(file);
            var name = Read("fullName")?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                name = fileName.Substring(0, fileName.Length - Suffix.Length);
            }

            var active = string.Equals(Read("active")?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
            calls.AppendLine("        ValidationRuleRuntime.Register(" + string.Join(", ",
                Quote(folder.Parent.Name),
                Quote(name),
                active ? "true" : "false",
                Quote(Read("errorConditionFormula")?.Trim()),
                Quote(Read("errorMessage")),
                Quote(Read("errorDisplayField")?.Trim())) + ");");
        }

        if (calls.Length == 0)
        {
            return null;
        }

        return "using System.Runtime.CompilerServices;\nusing Apex.System;\n\n" +
            "internal static class MoxygenValidationRuleRegistration\n{\n" +
            "    [ModuleInitializer]\n    internal static void Register()\n    {\n" +
            calls + "    }\n}\n";
    }

    private static string Quote(string value) =>
        value == null
            ? "null"
            : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
}
