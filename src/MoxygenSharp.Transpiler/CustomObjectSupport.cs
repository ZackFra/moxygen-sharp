using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

public sealed class CustomField
{
    public string Name { get; init; }
    public string Type { get; init; }
    public string ReferenceTo { get; init; }
    public string RelationshipName { get; init; }
}

public sealed class CustomObject
{
    public string Name { get; init; }
    public List<CustomField> Fields { get; } = new();
}

public static class CustomObjectSupport
{
    private static readonly Regex[] CustomTypePatterns =
    {
        new(@"\bnew\s+([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\b(?:List|Set|Map)\s*<[^>]*\b([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\bFROM\s+([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\btrigger\s+\w+\s+on\s+([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\b([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\s+(?!ABOVE\b|BELOW\b|AT\b|ABOVE_OR_BELOW\b)[A-Za-z_][\w]*\s*(?:[=;,)\[]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled)
    };
    private static readonly Regex FieldAccess = new(@"\.([A-Za-z][A-Za-z0-9_]*__c)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<CustomObject> Discover(IEnumerable<string> roots, IEnumerable<string> apexSources)
    {
        var objects = new Dictionary<string, CustomObject>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var meta in Directory.GetFiles(root, "*.object-meta.xml", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(meta).Replace(".object-meta.xml", "", StringComparison.OrdinalIgnoreCase);
                var custom = Get(objects, name);
                var folder = Path.GetDirectoryName(meta);
                var fieldsDir = Path.Combine(folder ?? root, "fields");
                if (!Directory.Exists(fieldsDir))
                {
                    continue;
                }

                foreach (var fieldFile in Directory.GetFiles(fieldsDir, "*.field-meta.xml"))
                {
                    var field = ReadField(fieldFile);
                    if (field != null && custom.Fields.All(existing => !string.Equals(existing.Name, field.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        custom.Fields.Add(field);
                    }
                }
            }
        }

        foreach (var source in apexSources)
        {
            var text = source ?? string.Empty;
            foreach (var pattern in CustomTypePatterns)
            {
                foreach (Match match in pattern.Matches(text))
                {
                    Get(objects, match.Groups[1].Value);
                }
            }
        }

        foreach (var source in apexSources)
        {
            var text = source ?? string.Empty;
            var mentioned = objects.Values.Where(custom => text.Contains(custom.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (mentioned.Count == 0)
            {
                continue;
            }

            foreach (Match match in FieldAccess.Matches(text))
            {
                var fieldName = match.Groups[1].Value;
                foreach (var custom in mentioned)
                {
                    if (custom.Fields.All(existing => !string.Equals(existing.Name, fieldName, StringComparison.OrdinalIgnoreCase)))
                    {
                        custom.Fields.Add(new CustomField { Name = fieldName, Type = "Text" });
                    }
                }
            }
        }

        return objects.Values.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string Emit(IReadOnlyList<CustomObject> objects)
    {
        var builder = new StringBuilder();
        builder.AppendLine("using System;");
        builder.AppendLine("using System.Runtime.CompilerServices;");
        builder.AppendLine("using Apex.System;");
        builder.AppendLine();
        builder.AppendLine("namespace Apex.SObjects;");
        builder.AppendLine();
        builder.AppendLine("internal static class MoxygenCustomObjectRegistration");
        builder.AppendLine("{");
        builder.AppendLine("    [ModuleInitializer]");
        builder.AppendLine("    internal static void Register()");
        builder.AppendLine("    {");
        var prefix = 0;
        foreach (var custom in objects)
        {
            var fields = string.Join(", ", custom.Fields.Select(field =>
                "new FieldDef(\"" + custom.Name + "\", \"" + field.Name + "\", " + DisplayType(field.Type) + ", " +
                Quote(field.RelationshipName) + ", " + Quote(field.ReferenceTo) + ", true)"));
            builder.AppendLine("        SchemaCatalog.RegisterCustom(\"" + custom.Name + "\", \"a" + prefix.ToString("00") + "\", new FieldDef[] { " + fields + " }, () => new " + custom.Name + "());");
            prefix++;
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        builder.AppendLine();

        foreach (var custom in objects)
        {
            builder.AppendLine("public class " + custom.Name + " : SObject");
            builder.AppendLine("{");
            builder.AppendLine("    public " + custom.Name + "() : base(\"" + custom.Name + "\") { }");
            builder.AppendLine("    public static SObjectType SObjectType => SchemaCatalog.GetType(\"" + custom.Name + "\");");
            foreach (var field in custom.Fields)
            {
                var clr = ClrType(field.Type);
                builder.AppendLine("    public " + clr + " " + field.Name + " { get => " + Getter(field) + "; set => put(\"" + field.Name + "\", value); }");
                if (!string.IsNullOrWhiteSpace(field.RelationshipName) && field.RelationshipName.EndsWith("__r", StringComparison.OrdinalIgnoreCase))
                {
                    builder.AppendLine("    public SObject " + field.RelationshipName + " => getSObject(\"" + field.RelationshipName + "\");");
                }
            }

            builder.AppendLine("}");
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static CustomObject Get(Dictionary<string, CustomObject> objects, string name)
    {
        if (!objects.TryGetValue(name, out var custom))
        {
            custom = new CustomObject { Name = name };
            objects[name] = custom;
        }

        return custom;
    }

    private static CustomField ReadField(string path)
    {
        var document = XDocument.Load(path);
        var ns = document.Root?.Name.Namespace ?? XNamespace.None;
        var name = document.Root?.Element(ns + "fullName")?.Value ?? Path.GetFileName(path).Replace(".field-meta.xml", "", StringComparison.OrdinalIgnoreCase);
        var type = document.Root?.Element(ns + "type")?.Value ?? "Text";
        var reference = document.Root?.Element(ns + "referenceTo")?.Value;
        var relationship = document.Root?.Element(ns + "relationshipName")?.Value;
        return new CustomField { Name = name, Type = type, ReferenceTo = reference, RelationshipName = relationship };
    }

    private static string DisplayType(string type) => (type ?? "Text") switch
    {
        "Checkbox" => "DisplayType.BOOLEAN",
        "Number" or "Currency" or "Percent" => "DisplayType.DOUBLE",
        "Date" => "DisplayType.DATE",
        "DateTime" => "DisplayType.DATETIME",
        "Lookup" or "MasterDetail" or "Hierarchy" => "DisplayType.REFERENCE",
        "Email" => "DisplayType.EMAIL",
        "Phone" => "DisplayType.PHONE",
        "Url" => "DisplayType.URL",
        "Picklist" => "DisplayType.PICKLIST",
        "MultiselectPicklist" => "DisplayType.MULTIPICKLIST",
        "TextArea" or "LongTextArea" or "Html" => "DisplayType.TEXTAREA",
        _ => "DisplayType.STRING"
    };

    private static string ClrType(string type) => (type ?? "Text") switch
    {
        "Checkbox" => "bool?",
        "Number" or "Currency" or "Percent" => "decimal?",
        "Date" => "Date",
        "DateTime" => "Datetime",
        "Lookup" or "MasterDetail" or "Hierarchy" => "ID",
        _ => "string"
    };

    private static string Getter(CustomField field)
    {
        var name = field.Name;
        return ClrType(field.Type) switch
        {
            "bool?" => "get(\"" + name + "\") as bool?",
            "decimal?" => "get(\"" + name + "\") == null ? null : Convert.ToDecimal(get(\"" + name + "\"))",
            "Date" => "get(\"" + name + "\") as Date",
            "Datetime" => "get(\"" + name + "\") as Datetime",
            "ID" => "get(\"" + name + "\") as ID",
            _ => "get(\"" + name + "\") as string"
        };
    }

    private static string Quote(string value) => value == null ? "null" : "\"" + value + "\"";
}
