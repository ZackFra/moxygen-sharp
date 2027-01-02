using System.Text;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

public sealed class CustomMetadataRow
{
    public string TypeName { get; init; }
    public Dictionary<string, string> Fields { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public static class MetadataSupport
{
    public static List<CustomMetadataRow> ReadCustomMetadata(IEnumerable<string> roots)
    {
        var rows = new List<CustomMetadataRow>();
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var (file, fileName) in Wide8BCompat.MetadataFiles(root))
            {
                var stem = fileName.Substring(0, fileName.Length - ".md-meta.xml".Length);
                var dot = stem.IndexOf('.');
                if (dot <= 0 || dot == stem.Length - 1)
                {
                    continue;
                }

                var row = new CustomMetadataRow { TypeName = stem.Substring(0, dot) + "__mdt" };
                var developerName = stem.Substring(dot + 1);
                row.Fields["DeveloperName"] = developerName;
                row.Fields["QualifiedApiName"] = developerName;
                var document = MetadataXml.Load(file);
                var ns = document.Root?.Name.Namespace ?? XNamespace.None;
                var label = document.Root?.Element(ns + "label")?.Value ?? developerName;
                row.Fields["MasterLabel"] = label;
                row.Fields["Label"] = label;
                row.Fields["Name"] = label;
                foreach (var value in document.Root?.Elements(ns + "values") ?? Enumerable.Empty<XElement>())
                {
                    var field = value.Element(ns + "field")?.Value;
                    if (string.IsNullOrWhiteSpace(field))
                    {
                        continue;
                    }

                    var raw = value.Element(ns + "value")?.Value;
                    // xsi:nil and empty values are null.
                    if (string.IsNullOrEmpty(raw)) raw = null;
                    row.Fields[field] = raw;
                }

                rows.Add(row);
            }
        }

        return rows;
    }

    public static string EmitLabels(IEnumerable<string> roots)
    {
        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var languages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.GetFiles(root, "*.labels-meta.xml", SearchOption.AllDirectories))
            {
                var document = MetadataXml.Load(file);
                var ns = document.Root?.Name.Namespace ?? XNamespace.None;
                foreach (var label in document.Root?.Elements(ns + "labels") ?? Enumerable.Empty<XElement>())
                {
                    var name = label.Element(ns + "fullName")?.Value;
                    var value = label.Element(ns + "value")?.Value ?? name;
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        labels[name] = value;
                        if (label.Element(ns + "language")?.Value.Trim() is { Length: > 0 } language && language != "en_US") languages[name] = language;
                    }
                }
            }
        }

        if (labels.Count == 0)
        {
            return null;
        }

        var builder = new StringBuilder();
        builder.AppendLine("namespace Apex.System;");
        builder.AppendLine();
        builder.AppendLine("public static class Label");
        builder.AppendLine("{");
        foreach (var label in labels.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
        {
            builder.AppendLine("    public static string " + label.Key + " => \"" + (label.Value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\";");
        }

        builder.AppendLine("    public static class c");
        builder.AppendLine("    {");
        foreach (var label in labels.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
        {
            builder.AppendLine("        public static string " + label.Key + " => Label." + label.Key + ";");
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.Append(Wide5ACompat.LabelRegistration(labels.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase), Wide23DSupport.LabelLanguages(languages))).ToString();
    }
}
