using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

public sealed class CustomField
{
    public string Name { get; init; }
    public string Type { get; set; }
    public string ReferenceTo { get; set; }
    public string RelationshipName { get; init; }
    public string[] PicklistValues { get; init; }
    public string[] PicklistLabels { get; init; }
    public string PicklistDefault { get; init; }
    public bool[] PicklistActive { get; init; }
    public string ControllingField { get; init; }
    public string[] PicklistDependencyControllers { get; init; }
    public string Formula { get; init; }
    public bool TreatBlanksAsZero { get; init; }
    public int Scale { get; set; }
    public string SummaryOperation { get; init; }
    public string SummaryForeignKey { get; init; }
    public string SummarizedField { get; init; }
    public string SummaryFilterField { get; init; }
    public string SummaryFilterOperation { get; init; }
    public string SummaryFilterValue { get; init; }
    public string SummaryFilters { get; init; }
    public string ReturnType { get; set; }
    public string DescribeMetadata { get; init; }
}

public sealed class CustomObject
{
    public string Name { get; init; }
    public string CustomSettingsType { get; set; }
    public string DescribeMetadata { get; set; }
    public List<CustomField> Fields { get; } = new();
}

public static partial class CustomObjectSupport
{
    private static readonly Regex[] CustomTypePatterns =
    {
        new(@"\bnew\s+([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\b(?:List|Set|Map)\s*<[^>]*\b([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\bFROM\s+([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\btrigger\s+\w+\s+on\s+([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\b([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\s*\.", RegexOptions.IgnoreCase | RegexOptions.Compiled),
        new(@"\b([A-Za-z][A-Za-z0-9_]*__(?:c|mdt|e|b|x))\s+(?!ABOVE\b|BELOW\b|AT\b|ABOVE_OR_BELOW\b)[A-Za-z_][\w]*\s*(?:[=;,)\(\[]|$)", RegexOptions.IgnoreCase | RegexOptions.Compiled)
    };
    private static readonly Regex FieldAccess = new(@"(?:\.|(?<![\w]))([A-Za-z][A-Za-z0-9_]*__c)\s*=", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DottedField = new(@"\.([A-Za-z][A-Za-z0-9_]*__c)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static List<CustomObject> Discover(IEnumerable<string> roots, IEnumerable<string> apexSources)
    {
        roots = roots.ToList();
        var objects = new Dictionary<string, CustomObject>(StringComparer.OrdinalIgnoreCase);
        GlobalValueSetSupport.Load(roots);
        apexSources = apexSources?.ToList();
        var standard = DiscoverStandard(roots, apexSources);
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var meta in Directory.GetFiles(root, "*.object-meta.xml", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(meta).Replace(".object-meta.xml", "", StringComparison.OrdinalIgnoreCase);
                if (StandardSchema.IsStandard(name))
                {
                    continue;
                }

                var custom = Get(objects, name);
                custom.DescribeMetadata ??= DescribeMetadataSupport.ReadObject(meta);
                var settingsType = ReadCustomSettingsType(meta);
                if (!string.IsNullOrWhiteSpace(settingsType))
                {
                    custom.CustomSettingsType = settingsType;
                }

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

        foreach (var row in MetadataSupport.ReadCustomMetadata(roots))
        {
            var custom = Get(objects, row.TypeName);
            foreach (var field in row.Fields.Keys)
            {
                if (custom.Fields.All(existing => !string.Equals(existing.Name, field, StringComparison.OrdinalIgnoreCase)))
                {
                    custom.Fields.Add(new CustomField { Name = field, Type = "Text" });
                }
            }
        }

        CatalogSchemaSupport.MergeCustom(objects, null);
        CatalogSchemaSupport.Include(objects.Values.Concat(standard));

        // Fields declared in metadata are not objects, even where `Obj__c.Field__c.getDescribe()` looks like a type.
        var declaredFields = new HashSet<string>(objects.Values.Concat(standard).SelectMany(o => o.Fields).Select(f => f.Name), StringComparer.OrdinalIgnoreCase);
        var declared = new HashSet<string>(objects.Keys, StringComparer.OrdinalIgnoreCase);
        foreach (var source in apexSources)
        {
            var text = source ?? string.Empty;
            for (var i = 0; i < CustomTypePatterns.Length; i++)
            {
                foreach (Match match in CustomTypePatterns[i].Matches(text))
                {
                    var group = match.Groups[1];
                    if (i > 0 && i != 2 && i != 3 && declaredFields.Contains(group.Value)) continue;
                    if (i >= 4 && group.Index > 0 && text[group.Index - 1] == '.' && !text.Substring(Math.Max(0, group.Index - 7), Math.Min(7, group.Index)).EndsWith("Schema.", StringComparison.OrdinalIgnoreCase)) continue;
                    Get(objects, group.Value);
                }
            }
        }

        Wide7BCompat.FindPhantoms(declared, objects.Keys, apexSources);
        var schema = new Dictionary<string, CustomObject>(objects, StringComparer.OrdinalIgnoreCase);
        foreach (var item in standard)
        {
            schema[item.Name] = item;
        }

        foreach (var field in standard.SelectMany(item => item.Fields))
        {
            ResolveSummaryType(schema, null, field);
        }

        foreach (var custom in objects.Values)
        {
            if ((string.Equals(custom.CustomSettingsType, "Hierarchy", StringComparison.OrdinalIgnoreCase) || string.Equals(custom.CustomSettingsType, "List", StringComparison.OrdinalIgnoreCase))
                && custom.Fields.All(existing => !string.Equals(existing.Name, "SetupOwnerId", StringComparison.OrdinalIgnoreCase)))
            {
                custom.Fields.Add(new CustomField
                {
                    Name = "SetupOwnerId",
                    Type = "Lookup",
                    ReferenceTo = "User,Profile,Organization",
                    RelationshipName = "SetupOwner"
                });
            }

            foreach (var field in custom.Fields)
            {
                ResolveSummaryType(schema, custom, field);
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

            foreach (Match match in FieldAccess.Matches(text).Cast<Match>().Concat(DottedField.Matches(text).Cast<Match>()))
            {
                var fieldName = match.Groups[1].Value;
                foreach (var custom in mentioned)
                {
                    if (custom.Fields.All(existing => !string.Equals(existing.Name, fieldName, StringComparison.OrdinalIgnoreCase))
                        && !Wide11CCompat.OwnedElsewhere(text, match.Groups[1].Index, fieldName, custom, schema))
                    {
                        custom.Fields.Add(new CustomField { Name = fieldName, Type = "Text" });
                    }
                }
            }
        }

        foreach (var item in objects.Values.Concat(standard)) AddCompoundComponents(item);

        return objects.Values.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Address and geolocation fields expose their parts as Name__Part__s.
    private static void AddCompoundComponents(CustomObject owner)
    {
        foreach (var field in owner.Fields.ToList())
        {
            if (field.Type is not ("Address" or "Location") || !field.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) continue;
            var stem = field.Name.Substring(0, field.Name.Length - 3);
            var parts = field.Type == "Address"
                ? new[] { "Street", "City", "PostalCode", "StateCode", "CountryCode", "Latitude", "Longitude", "GeocodeAccuracy" }
                : new[] { "Latitude", "Longitude" };
            foreach (var part in parts)
            {
                var name = stem + "__" + part + "__s";
                if (owner.Fields.Any(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))) continue;
                owner.Fields.Add(new CustomField
                {
                    Name = name,
                    Type = part is "Latitude" or "Longitude" ? "Number" : part is "StateCode" or "CountryCode" or "GeocodeAccuracy" ? "Picklist" : part == "Street" ? "TextArea" : "Text"
                });
            }
        }
    }

    public static string Emit(IReadOnlyList<CustomObject> objects) => Emit(objects, Array.Empty<string>());

    public static string Emit(IReadOnlyList<CustomObject> objects, IEnumerable<string> roots)
    {
        var metadataRows = MetadataSupport.ReadCustomMetadata(roots);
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
            var fields = string.Join(", ", custom.Fields.Select(field => FieldDefLiteral(custom, field)));
            builder.AppendLine("        SchemaCatalog.RegisterCustom(\"" + custom.Name + "\", \"a" + prefix.ToString("00") + "\", new FieldDef[] { " + fields + " }, () => new " + custom.Name + "(), " + Quote(custom.CustomSettingsType) + ");");
            if (custom.DescribeMetadata != null)
            {
                builder.AppendLine("        ObjectMetadata.Register(\"" + custom.Name + "\", " + DescribeMetadataSupport.Literal(custom.DescribeMetadata) + ");");
            }

            prefix++;
        }
        builder.Append(ShareRegistration(objects));
        EmitStandardRegistration(builder);

        foreach (var row in metadataRows)
        {
            builder.AppendLine("        {");
            builder.AppendLine("            var seeded = new " + row.TypeName + "();");
            var owner = objects.FirstOrDefault(o => string.Equals(o.Name, row.TypeName, StringComparison.OrdinalIgnoreCase));
            foreach (var field in row.Fields)
            {
                var declared = owner?.Fields.FirstOrDefault(f => f.DescribeMetadata != null && string.Equals(f.Name, field.Key, StringComparison.OrdinalIgnoreCase));
                // Text fields keep values such as "7" or "true" as text.
                var text = field.Value != null && declared != null && DisplayType(EffectiveType(declared)) is "DisplayType.STRING" or "DisplayType.TEXTAREA"
                    or "DisplayType.EMAIL" or "DisplayType.PHONE" or "DisplayType.URL" or "DisplayType.PICKLIST" or "DisplayType.MULTIPICKLIST";
                builder.AppendLine("            seeded.put(\"" + field.Key + "\", " + (text ? TextLiteral(field.Value) : Literal(field.Value)) + ");");
            }

            builder.AppendLine("            CustomMetadataStore.Register(seeded);");
            builder.AppendLine("        }");
        }

        builder.AppendLine("    }");
        builder.AppendLine("}");
        builder.AppendLine();

        foreach (var custom in objects)
        {
            var metadata = custom.Name.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase);
            builder.AppendLine("public class " + custom.Name + " : SObject");
            builder.AppendLine("{");
            builder.AppendLine("    public " + custom.Name + "() : base(\"" + custom.Name + "\") { }");
            builder.AppendLine("    public static SObjectType SObjectType => SchemaCatalog.GetType(\"" + custom.Name + "\");");
            builder.Append(ShareMembers(custom, objects));
            builder.Append(HistoryMembers(custom, objects));
            builder.Append(AccessMember(custom));
            builder.Append(ChangeEventMembers(custom));
            if (metadata)
            {
                builder.AppendLine("    public string DeveloperName { get => get(\"DeveloperName\") as string; set => put(\"DeveloperName\", value); }");
                builder.AppendLine("    public string MasterLabel { get => get(\"MasterLabel\") as string; set => put(\"MasterLabel\", value); }");
                builder.AppendLine("    public string Label { get => get(\"Label\") as string; set => put(\"Label\", value); }");
                if (!custom.Fields.Any(f => string.Equals(f.Name, "Language", StringComparison.OrdinalIgnoreCase))) builder.AppendLine("    public string Language { get => get(\"Language\") as string; set => put(\"Language\", value); }");
                builder.AppendLine("    public static " + custom.Name + " getInstance(string developerName) => ConfigCompat.FindMetadata<" + custom.Name + ">(\"" + custom.Name + "\", developerName);");
            }
            else if (string.Equals(custom.CustomSettingsType, "Hierarchy", StringComparison.OrdinalIgnoreCase))
            {
                builder.AppendLine("    public static " + custom.Name + " getInstance() => (" + custom.Name + ") CustomSettingRuntime.GetInstance(\"" + custom.Name + "\");");
                builder.AppendLine("    public static " + custom.Name + " getInstance(string owner) => (" + custom.Name + ") CustomSettingRuntime.GetInstance(\"" + custom.Name + "\", owner);");
                builder.AppendLine("    public static " + custom.Name + " getOrgDefaults() => (" + custom.Name + ") CustomSettingRuntime.GetOrgDefaults(\"" + custom.Name + "\");");
                builder.AppendLine("    public static " + custom.Name + " getValues(string owner) => (" + custom.Name + ") CustomSettingRuntime.GetValues(\"" + custom.Name + "\", owner);");
            }
            else if (string.Equals(custom.CustomSettingsType, "List", StringComparison.OrdinalIgnoreCase))
            {
                builder.AppendLine("    public static " + custom.Name + " getInstance(string dataSetName) => (" + custom.Name + ") CustomSettingRuntime.GetListValue(\"" + custom.Name + "\", dataSetName);");
                builder.AppendLine("    public static " + custom.Name + " getValues(string dataSetName) => (" + custom.Name + ") CustomSettingRuntime.GetListValue(\"" + custom.Name + "\", dataSetName);");
                builder.AppendLine("    public static Map<string, " + custom.Name + "> getAll()");
                builder.AppendLine("    {");
                builder.AppendLine("        var all = new Map<string, " + custom.Name + ">();");
                builder.AppendLine("        foreach (var pair in CustomSettingRuntime.GetListAll(\"" + custom.Name + "\"))");
                builder.AppendLine("        {");
                builder.AppendLine("            all.put(pair.Key, pair.Value as " + custom.Name + ");");
                builder.AppendLine("        }");
                builder.AppendLine("        return all;");
                builder.AppendLine("    }");
            }

            if (metadata)
            {
                builder.AppendLine("    public static Map<string, " + custom.Name + "> getAll() => ConfigCompat.AllMetadata<" + custom.Name + ">(\"" + custom.Name + "\");");
            }
            foreach (var field in custom.Fields)
            {
                if (string.Equals(field.Name, custom.Name, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (metadata && (string.Equals(field.Name, "DeveloperName", StringComparison.OrdinalIgnoreCase) || string.Equals(field.Name, "MasterLabel", StringComparison.OrdinalIgnoreCase) || string.Equals(field.Name, "Label", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var clr = ClrType(EffectiveType(field));
                builder.AppendLine("    public " + clr + " " + field.Name + " { get => " + Getter(field) + "; set => put(\"" + field.Name + "\", value); }");
                if (!string.IsNullOrWhiteSpace(field.ReferenceTo) && field.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
                {
                    var parentRelationship = field.Name.Substring(0, field.Name.Length - 3) + "__r";
                    builder.AppendLine("    public SObject " + parentRelationship + " { get => getSObject(\"" + parentRelationship + "\"); set => AssignParent(\"" + parentRelationship + "\", value); }");
                }
            }

            var childNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var child in ChildOrder(objects.Concat(StandardObjects)))
            {
                foreach (var field in child.Fields)
                {
                    if (string.IsNullOrWhiteSpace(field.ReferenceTo) || string.IsNullOrWhiteSpace(field.RelationshipName) || IsShare(child.Name) || IsHistory(child.Name))
                    {
                        continue;
                    }

                    var targets = field.ReferenceTo.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (!targets.Any(target => string.Equals(target, custom.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    var childRelationship = field.RelationshipName.EndsWith("__r", StringComparison.OrdinalIgnoreCase)
                        ? field.RelationshipName
                        : field.RelationshipName + "__r";
                    if (!FirstChildRelationship(childNames, childRelationship)) continue;
                    builder.AppendLine("    public List<" + child.Name + "> " + childRelationship + " => CastChildren<" + child.Name + ">(getSObjects(\"" + childRelationship + "\"));");
                }
            }

            if (objects.Concat(StandardObjects).Any(child => child.Fields.Any(field =>
                !string.IsNullOrWhiteSpace(field.ReferenceTo)
                && field.ReferenceTo.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Any(target => string.Equals(target, custom.Name, StringComparison.OrdinalIgnoreCase)))))
            {
                builder.AppendLine("    private static List<T> CastChildren<T>(List<SObject> records) where T : SObject");
                builder.AppendLine("    {");
                builder.AppendLine("        if (records == null)");
                builder.AppendLine("        {");
                builder.AppendLine("            return new List<T>();");
                builder.AppendLine("        }");
                builder.AppendLine("        var result = new List<T>();");
                builder.AppendLine("        foreach (var record in records)");
                builder.AppendLine("        {");
                builder.AppendLine("            result.add(record as T);");
                builder.AppendLine("        }");
                builder.AppendLine("        return result;");
                builder.AppendLine("    }");
            }

            builder.AppendLine("}");
            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static string FieldDefLiteral(CustomObject custom, CustomField field) =>
                "new FieldDef(\"" + custom.Name + "\", \"" + field.Name + "\", " + DisplayType(EffectiveType(field)) + ", " +
                Quote(field.RelationshipName) + ", " + Quote(field.ReferenceTo) + ", true, " + PicklistLiteral(field.PicklistValues) +
                ", " + Quote(field.Formula) + ", " + (field.TreatBlanksAsZero ? "true" : "false") + ", " + field.Scale +
                ", " + Quote(field.SummaryOperation) + ", " + Quote(field.SummaryForeignKey) + ", " + Quote(field.SummarizedField) +
                ", " + Quote(field.SummaryFilterField) + ", " + Quote(field.SummaryFilterOperation) + ", " + Quote(field.SummaryFilterValue) +
                ", true, true, " + (string.Equals(field.Type, "MasterDetail", StringComparison.OrdinalIgnoreCase) ? "true" : "false") +
                ", " + Quote(field.SummaryFilters) + ", " + PicklistLiteral(field.PicklistLabels) +
                ", " + Quote(field.PicklistDefault) + ", " + BoolLiteral(field.PicklistActive) +
                ", " + Quote(field.ControllingField) + ", " + PicklistLiteral(field.PicklistDependencyControllers) + ")" +
                (field.DescribeMetadata == null ? "" : " { Metadata = FieldMetadata.Parse(" + DescribeMetadataSupport.Literal(field.DescribeMetadata) + ") }");

    private static CustomObject Get(Dictionary<string, CustomObject> objects, string name)
    {
        if (!objects.TryGetValue(name, out var custom))
        {
            custom = new CustomObject { Name = name };
            objects[name] = custom;
        }

        return custom;
    }

    private static string ReadCustomSettingsType(string path)
    {
        var document = MetadataXml.Load(path);
        var ns = document.Root?.Name.Namespace ?? XNamespace.None;
        return document.Root?.Element(ns + "customSettingsType")?.Value;
    }

    private static CustomField ReadField(string path)
    {
        var document = MetadataXml.Load(path);
        var ns = document.Root?.Name.Namespace ?? XNamespace.None;
        var name = document.Root?.Element(ns + "fullName")?.Value ?? Path.GetFileName(path).Replace(".field-meta.xml", "", StringComparison.OrdinalIgnoreCase);
        var type = document.Root?.Element(ns + "type")?.Value ?? "Text";
        var reference = document.Root?.Element(ns + "referenceTo")?.Value;
        var relationship = document.Root?.Element(ns + "relationshipName")?.Value;
        var picklistEntries = (GlobalValueSetSupport.Values(document.Root) ?? document.Descendants(ns + "value"))
            .Select(value => new
            {
                Value = value.Element(ns + "fullName")?.Value ?? value.Element(ns + "label")?.Value,
                Label = value.Element(ns + "label")?.Value,
                Default = string.Equals(value.Element(ns + "default")?.Value, "true", StringComparison.OrdinalIgnoreCase),
                Active = !string.Equals(value.Element(ns + "isActive")?.Value, "false", StringComparison.OrdinalIgnoreCase)
            })
            .Where(value => !string.IsNullOrWhiteSpace(value.Value))
            .GroupBy(value => value.Value, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToArray();
        var picklist = picklistEntries.Select(value => value.Value).ToArray();
        var picklistLabels = picklistEntries.Select(value => string.IsNullOrWhiteSpace(value.Label) ? value.Value : value.Label).ToArray();
        var picklistActive = picklistEntries.Select(value => value.Active).ToArray();
        var picklistDefault = picklistEntries.FirstOrDefault(value => value.Default)?.Value;
        var valueSet = document.Root?.Element(ns + "valueSet");
        var controllingField = valueSet?.Element(ns + "controllingField")?.Value;
        var dependencyMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var settings in valueSet?.Elements(ns + "valueSettings") ?? Enumerable.Empty<XElement>())
        {
            var valueName = settings.Element(ns + "valueName")?.Value;
            if (string.IsNullOrWhiteSpace(valueName))
            {
                continue;
            }

            if (!dependencyMap.TryGetValue(valueName, out var controllers))
            {
                controllers = new List<string>();
                dependencyMap[valueName] = controllers;
            }

            foreach (var controllingValue in settings.Elements(ns + "controllingFieldValue"))
            {
                var controlling = controllingValue.Value;
                if (string.IsNullOrWhiteSpace(controlling)
                    || controllers.Any(existing => string.Equals(existing, controlling, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                controllers.Add(controlling);
            }
        }

        var picklistDependencyControllers = picklist.Length == 0 || string.IsNullOrWhiteSpace(controllingField)
            ? null
            : picklist.Select(value => dependencyMap.TryGetValue(value, out var controllers)
                ? string.Join("\u001f", controllers)
                : string.Empty).ToArray();
        var formula = document.Root?.Element(ns + "formula")?.Value;
        var treatBlanks = document.Root?.Element(ns + "formulaTreatBlanksAs")?.Value;
        var scaleText = document.Root?.Element(ns + "scale")?.Value;
        var scale = 0;
        if (!string.IsNullOrWhiteSpace(scaleText))
        {
            int.TryParse(scaleText, out scale);
        }

        var summaryOperation = document.Root?.Element(ns + "summaryOperation")?.Value;
        var summaryForeignKey = document.Root?.Element(ns + "summaryForeignKey")?.Value;
        var summarizedField = document.Root?.Element(ns + "summarizedField")?.Value;
        string filterField = null;
        string filterOperation = null;
        string filterValue = null;
        var filters = document.Root?.Elements(ns + "summaryFilterItems").ToList() ?? new List<XElement>();
        var filter = filters.FirstOrDefault();
        if (filter != null)
        {
            filterField = filter.Element(ns + "field")?.Value;
            filterOperation = filter.Element(ns + "operation")?.Value;
            filterValue = filter.Element(ns + "value")?.Value;
        }

        var encodedFilters = string.Join("\u001e", filters.Select(item =>
            (item.Element(ns + "field")?.Value ?? string.Empty) + "\u001f" +
            (item.Element(ns + "operation")?.Value ?? string.Empty) + "\u001f" +
            (item.Element(ns + "value")?.Value ?? string.Empty)));

        return new CustomField
        {
            Name = name,
            Type = type,
            DescribeMetadata = DescribeMetadataSupport.ReadField(document.Root),
            ReferenceTo = reference,
            RelationshipName = relationship,
            PicklistValues = picklist.Length == 0 ? null : picklist,
            PicklistLabels = picklist.Length == 0 ? null : picklistLabels,
            PicklistDefault = picklistDefault,
            PicklistActive = picklist.Length == 0 ? null : picklistActive,
            ControllingField = string.IsNullOrWhiteSpace(controllingField) ? null : controllingField.Trim(),
            PicklistDependencyControllers = picklistDependencyControllers,
            Formula = string.IsNullOrWhiteSpace(formula) ? null : formula,
            TreatBlanksAsZero = string.Equals(treatBlanks, "BlankAsZero", StringComparison.OrdinalIgnoreCase),
            Scale = scale,
            SummaryOperation = string.IsNullOrWhiteSpace(summaryOperation) ? null : summaryOperation.Trim(),
            SummaryForeignKey = string.IsNullOrWhiteSpace(summaryForeignKey) ? null : summaryForeignKey.Trim(),
            SummarizedField = string.IsNullOrWhiteSpace(summarizedField) ? null : summarizedField.Trim(),
            SummaryFilterField = string.IsNullOrWhiteSpace(filterField) ? null : filterField.Trim(),
            SummaryFilterOperation = string.IsNullOrWhiteSpace(filterOperation) ? null : filterOperation.Trim(),
            SummaryFilterValue = filterValue,
            SummaryFilters = string.IsNullOrWhiteSpace(encodedFilters) ? null : encodedFilters
        };
    }

    private static void ResolveSummaryType(Dictionary<string, CustomObject> objects, CustomObject custom, CustomField field)
    {
        if (!string.Equals(field.Type, "Summary", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(field.SummaryOperation))
        {
            return;
        }

        field.ReturnType = "Number";
        if (string.Equals(field.SummaryOperation, "count", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(field.SummarizedField))
        {
            field.Type = "Number";
            return;
        }

        var summarized = field.SummarizedField;
        var dot = summarized.LastIndexOf('.');
        var childName = dot < 0 ? null : summarized.Substring(0, dot);
        var childFieldName = dot < 0 ? summarized : summarized.Substring(dot + 1);
        CustomField childField = null;
        if (!string.IsNullOrWhiteSpace(childName) && objects.TryGetValue(childName, out var child))
        {
            childField = child.Fields.FirstOrDefault(item => string.Equals(item.Name, childFieldName, StringComparison.OrdinalIgnoreCase));
        }

        var resolved = childField?.Type ?? StandardSchema.SummaryType(childName, childFieldName) ?? "Number";
        if (string.Equals(resolved, "Summary", StringComparison.OrdinalIgnoreCase))
        {
            resolved = childField?.ReturnType ?? "Number";
        }

        field.ReturnType = resolved;
        field.Type = resolved;
        if (field.Scale == 0 && childField != null)
        {
            field.Scale = childField.Scale;
        }
    }

    private static string EffectiveType(CustomField field) =>
        string.IsNullOrWhiteSpace(field.ReturnType) ? field.Type : field.ReturnType;

    private static string DisplayType(string type) => (type ?? "Text") switch
    {
        "Checkbox" => "DisplayType.BOOLEAN",
        "Number" => "DisplayType.DOUBLE",
        "Currency" => "DisplayType.CURRENCY",
        "Percent" => "DisplayType.PERCENT",
        "Date" => "DisplayType.DATE",
        "DateTime" => "DisplayType.DATETIME",
        "Time" => "DisplayType.TIME",
        "Lookup" or "MasterDetail" or "Hierarchy" or "MetadataRelationship" => "DisplayType.REFERENCE",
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
        "Time" => "Time",
        "Lookup" or "MasterDetail" or "Hierarchy" => "ID",
        _ => "string"
    };

    private static string Getter(CustomField field)
    {
        var name = field.Name;
        if (field.Type == "MetadataRelationship") return "get(\"" + name + "\")?.ToString()";
        return ClrType(EffectiveType(field)) switch
        {
            "bool?" => string.IsNullOrEmpty(field.Formula) ? "Checkbox(\"" + name + "\")" : "get(\"" + name + "\") as bool?",
            "decimal?" => "get(\"" + name + "\") == null ? null : Convert.ToDecimal(get(\"" + name + "\"))",
            "Date" => "get(\"" + name + "\") as Date",
            "Datetime" => "get(\"" + name + "\") as Datetime",
            "Time" => "get(\"" + name + "\") as Time",
            "ID" => "get(\"" + name + "\") as ID",
            _ => "TextField(\"" + name + "\")"
        };
    }

    private static string Quote(string value) => value == null ? "null" : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";

    private static string PicklistLiteral(string[] values)
    {
        if (values == null || values.Length == 0) return "null";
        return "new[] { " + string.Join(", ", values.Select(value => "\"" + value.Replace("\"", "\\\"") + "\"")) + " }";
    }

    private static string BoolLiteral(bool[] values)
    {
        if (values == null || values.Length == 0) return "null";
        return "new[] { " + string.Join(", ", values.Select(value => value ? "true" : "false")) + " }";
    }

    private static string Literal(string value)
    {
        if (value == null) return "null";
        if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase)) return value.ToLowerInvariant();
        if (decimal.TryParse(value, global::System.Globalization.NumberStyles.Number, global::System.Globalization.CultureInfo.InvariantCulture, out _)) return value;
        return TextLiteral(value);
    }

    private static string TextLiteral(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
    }
}
