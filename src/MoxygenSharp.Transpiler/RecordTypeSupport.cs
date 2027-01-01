using System.Text;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

public sealed class RecordTypeMetadata
{
    public string ObjectName { get; init; }
    public string DeveloperName { get; init; }
    public string Label { get; init; }
    public bool Active { get; init; }
    public string Description { get; init; }
}

public static class RecordTypeSupport
{
    public static List<RecordTypeMetadata> Discover(IEnumerable<string> roots)
    {
        var rows = new Dictionary<string, RecordTypeMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.GetFiles(root, "*.recordType-meta.xml", SearchOption.AllDirectories))
            {
                var row = Read(file);
                if (row == null)
                {
                    continue;
                }

                rows[row.ObjectName + "." + row.DeveloperName] = row;
            }
        }

        return rows.Values
            .OrderBy(item => item.ObjectName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.DeveloperName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string Emit(IReadOnlyList<RecordTypeMetadata> rows)
    {
        if (rows == null || rows.Count == 0)
        {
            return null;
        }

        var builder = new StringBuilder();
        builder.AppendLine("using System.Runtime.CompilerServices;");
        builder.AppendLine("using Apex.System;");
        builder.AppendLine();
        builder.AppendLine("internal static class MoxygenRecordTypeRegistration");
        builder.AppendLine("{");
        builder.AppendLine("    [ModuleInitializer]");
        builder.AppendLine("    internal static void Register()");
        builder.AppendLine("    {");
        foreach (var row in rows)
        {
            builder.AppendLine(
                "        RecordTypeCatalog.Register(" +
                Quote(row.ObjectName) + ", " +
                Quote(row.DeveloperName) + ", " +
                Quote(row.Label) + ", " +
                (row.Active ? "true" : "false") + ", " +
                Quote(row.Description) + ");");
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static RecordTypeMetadata Read(string path)
    {
        var folder = Path.GetDirectoryName(path);
        if (folder == null || !string.Equals(Path.GetFileName(folder), "recordTypes", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var objectFolder = Path.GetDirectoryName(folder);
        var objectName = objectFolder == null ? null : Path.GetFileName(objectFolder);
        if (string.IsNullOrWhiteSpace(objectName))
        {
            return null;
        }

        var fileName = Path.GetFileName(path);
        var developerName = fileName.Substring(0, fileName.Length - ".recordType-meta.xml".Length);
        var document = XDocument.Load(path);
        var ns = document.Root?.Name.Namespace ?? XNamespace.None;
        var fullName = document.Root?.Element(ns + "fullName")?.Value;
        if (!string.IsNullOrWhiteSpace(fullName))
        {
            developerName = fullName.Trim();
        }

        var label = document.Root?.Element(ns + "label")?.Value ?? developerName;
        var activeText = document.Root?.Element(ns + "active")?.Value;
        var active = !string.Equals(activeText, "false", StringComparison.OrdinalIgnoreCase);
        var description = document.Root?.Element(ns + "description")?.Value;
        return new RecordTypeMetadata
        {
            ObjectName = objectName,
            DeveloperName = developerName,
            Label = label,
            Active = active,
            Description = string.IsNullOrWhiteSpace(description) ? null : description
        };
    }

    private static string Quote(string value) =>
        value == null ? "null" : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
