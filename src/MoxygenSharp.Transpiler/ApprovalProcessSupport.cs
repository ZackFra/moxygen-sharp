using System.Text;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Embeds approval process and workflow metadata in the generated assembly.
// The runtime parses the XML on first use.
public static class ApprovalProcessSupport
{
    public static string Emit(IEnumerable<string> roots)
    {
        var calls = new StringBuilder();
        var directories = roots.Where(Directory.Exists).ToList();
        Collect(calls, directories, "approvalProcesses", "approvalProcess", "RegisterProcess");
        Collect(calls, directories, "workflows", "workflow", "RegisterWorkflow");
        Collect(calls, directories, "matchingRules", "matchingRule", "DuplicateRuleRuntime.RegisterMatchingRules");
        Collect(calls, directories, "duplicateRules", "duplicateRule", "DuplicateRuleRuntime.RegisterDuplicateRule");
        Collect(calls, directories, "assignmentRules", "assignmentRules", "AssignmentRuleRuntime.Register");
        Collect(calls, directories, "settings", "settings", "AssignmentRuleRuntime.RegisterSettings");
        Wide7BCompat.CollectLookupFilters(calls, directories, Quote);
        if (calls.Length == 0)
        {
            return null;
        }

        return "using System.Runtime.CompilerServices;\nusing Apex.System;\n\n" +
            "internal static class MoxygenApprovalRegistration\n{\n" +
            "    [ModuleInitializer]\n    internal static void Register()\n    {\n" +
            calls + "    }\n}\n";
    }

    private static void Collect(StringBuilder calls, List<string> roots, string folder, string suffix, string method)
    {
        var files = roots.SelectMany(root => Directory.GetFiles(root, "*." + suffix + "-meta.xml", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(root, "*." + suffix, SearchOption.AllDirectories)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!string.Equals(new FileInfo(file).Directory?.Name, folder, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (folder == "settings" && Path.GetFileName(file).Split('.')[0] is not ("Case" or "LeadConfig")) continue;
            XElement root;
            try { root = MetadataXml.Load(file).Root; }
            catch (System.Xml.XmlException) when (method.Contains('.')) { continue; }
            if (root == null)
            {
                continue;
            }

            var fileName = Path.GetFileName(file);
            var name = fileName.Substring(0, fileName.LastIndexOf("." + suffix, StringComparison.OrdinalIgnoreCase));
            calls.AppendLine("        " + (method.Contains('.') ? "" : "ApprovalRuntime.") + method + "(" + Quote(name) + ", " + Quote(root.ToString(SaveOptions.DisableFormatting)) + ");");
        }
    }

    private static string Quote(string value) =>
        "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
}
