using System.Text;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

public sealed class ProfileRecordTypeMetadata
{
    public string ProfileName { get; init; }
    public string ObjectName { get; init; }
    public string DeveloperName { get; init; }
    public bool Visible { get; init; }
    public bool Default { get; init; }
    public bool PersonAccountDefault { get; init; }
}

public static class ProfileRecordTypeSupport
{
    // Local current profile is System Administrator. Salesforce source files
    // for that standard profile are commonly named Admin.profile-meta.xml.
    private static readonly string[] CurrentProfileNames =
    {
        "Admin",
        "System_Administrator",
        "System Administrator"
    };

    public static List<ProfileRecordTypeMetadata> Discover(IEnumerable<string> roots)
    {
        var profiles = new Dictionary<string, List<ProfileRecordTypeMetadata>>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.GetFiles(root, "*.profile-meta.xml", SearchOption.AllDirectories))
            {
                var name = ProfileName(file);
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                profiles[name] = Read(file, name);
            }
        }

        if (profiles.Count == 0)
        {
            return null;
        }

        foreach (var alias in CurrentProfileNames)
        {
            if (profiles.TryGetValue(alias, out var rows))
            {
                return rows;
            }
        }

        if (profiles.Count == 1)
        {
            return profiles.Values.First();
        }

        return null;
    }

    public static string Emit(IReadOnlyList<ProfileRecordTypeMetadata> rows)
    {
        if (rows == null)
        {
            return null;
        }

        var builder = new StringBuilder();
        builder.AppendLine("using System.Runtime.CompilerServices;");
        builder.AppendLine("using Apex.System;");
        builder.AppendLine();
        builder.AppendLine("internal static class MoxygenProfileRecordTypeRegistration");
        builder.AppendLine("{");
        builder.AppendLine("    [ModuleInitializer]");
        builder.AppendLine("    internal static void Register()");
        builder.AppendLine("    {");
        builder.AppendLine("        ProfileRecordTypeCatalog.Reset();");
        builder.AppendLine("        ProfileRecordTypeCatalog.MarkLoaded();");
        foreach (var row in rows)
        {
            builder.AppendLine(
                "        ProfileRecordTypeCatalog.Register(" +
                Quote(row.ObjectName) + ", " +
                Quote(row.DeveloperName) + ", " +
                (row.Visible ? "true" : "false") + ", " +
                (row.Default ? "true" : "false") + ", " +
                (row.PersonAccountDefault ? "true" : "false") + ");");
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static List<ProfileRecordTypeMetadata> Read(string path, string profileName)
    {
        var rows = new List<ProfileRecordTypeMetadata>();
        var document = MetadataXml.Load(path);
        var ns = document.Root?.Name.Namespace ?? XNamespace.None;
        foreach (var element in document.Root?.Elements(ns + "recordTypeVisibilities") ?? Enumerable.Empty<XElement>())
        {
            var recordType = element.Element(ns + "recordType")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(recordType))
            {
                continue;
            }

            var split = recordType.LastIndexOf('.');
            if (split <= 0 || split == recordType.Length - 1)
            {
                continue;
            }

            rows.Add(new ProfileRecordTypeMetadata
            {
                ProfileName = profileName,
                ObjectName = recordType.Substring(0, split),
                DeveloperName = recordType.Substring(split + 1),
                Visible = IsTrue(element.Element(ns + "visible")?.Value),
                Default = IsTrue(element.Element(ns + "default")?.Value),
                PersonAccountDefault = IsTrue(element.Element(ns + "personAccountDefault")?.Value)
            });
        }

        return rows;
    }

    private static string ProfileName(string path)
    {
        var fileName = Path.GetFileName(path);
        const string suffix = ".profile-meta.xml";
        if (fileName.Length <= suffix.Length ||
            !fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return fileName.Substring(0, fileName.Length - suffix.Length);
    }

    private static bool IsTrue(string value) =>
        string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

    private static string Quote(string value) =>
        value == null ? "null" : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
