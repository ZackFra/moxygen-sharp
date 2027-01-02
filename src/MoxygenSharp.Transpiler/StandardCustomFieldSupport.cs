using System.Text;

namespace MoxygenSharp.Transpiler;

// Discovers custom fields on standard objects and emits typed accessors for them.
// Standard object classes live in the runtime assembly, so accessors are
// extension methods generated next to the transpiled code.
public static partial class CustomObjectSupport
{
    internal static List<CustomObject> StandardObjects { get; private set; } = new();

    public static bool HasStandardFields => StandardObjects.Count > 0;

    private static List<CustomObject> DiscoverStandard(IEnumerable<string> roots, IEnumerable<string> sources)
    {
        var found = new Dictionary<string, CustomObject>(StringComparer.OrdinalIgnoreCase);
        var files = roots.Where(Directory.Exists)
            .SelectMany(root => Directory.GetFiles(root, "*.field-meta.xml", SearchOption.AllDirectories))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(file => file, StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var folder = new FileInfo(file).Directory;
            if (folder?.Parent == null || !string.Equals(folder.Name, "fields", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var target in StandardSchema.Targets(folder.Parent.Name))
            {
                if (!Path.GetFileName(file).EndsWith("__c.field-meta.xml", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var field = ReadField(file);
                if (field?.Name == null || !field.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (string.Equals(field.Type, "Hierarchy", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(field.ReferenceTo))
                {
                    field.ReferenceTo = target;
                }

                var owner = Get(found, target);
                if (owner.Fields.All(existing => !string.Equals(existing.Name, field.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    owner.Fields.Add(field);
                }
            }
        }

        Wide8BCompat.InferAddressFields(roots, sources, (target, name) =>
        {
            var owner = Get(found, target);
            if (owner.Fields.All(f => !string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))) owner.Fields.Add(new CustomField { Name = name, Type = "Address" });
        });
        CatalogSchemaSupport.MergeCustom(new Dictionary<string, CustomObject>(StringComparer.OrdinalIgnoreCase), found);
        MirrorPersonFields(found, sources);
        StandardObjects = found.Values.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return StandardObjects;
    }

    private static void EmitStandardRegistration(StringBuilder builder)
    {
        foreach (var owner in StandardObjects)
        {
            var fields = string.Join(", ", owner.Fields.Select(field => FieldDefLiteral(owner, field)));
            builder.AppendLine("        SchemaCatalog.RegisterStandardCustomFields(\"" + CatalogSchemaSupport.ApiFor(owner.Name) + "\", new FieldDef[] { " + fields + " });");
        }
    }

    public static string EmitStandardFields(IReadOnlyList<CustomObject> customObjects, IEnumerable<TranspileResult> results)
    {
        // Custom lookups to standard objects add child relationships to those objects.
        if (!HasStandardFields && !customObjects.Any(custom => custom.Fields.Any(field =>
                !string.IsNullOrWhiteSpace(field.RelationshipName) && field.ReferenceTo != null
                && field.ReferenceTo.Split(',', StringSplitOptions.TrimEntries).Any(t => StandardSchema.Canonical(t) is not (null or "AggregateResult")))))
        {
            return null;
        }

        var all = StandardObjects.Concat(customObjects).ToList();
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var custom in customObjects)
        {
            known[custom.Name] = custom.Name;
        }

        string TypeOf(string reference)
        {
            var target = reference?.Trim();
            if (string.IsNullOrEmpty(target) || target.Contains(','))
            {
                return "SObject";
            }

            if (known.TryGetValue(target, out var custom))
            {
                return custom;
            }

            var standard = StandardSchema.Canonical(target);
            return standard is null or "AggregateResult" ? "SObject" : standard;
        }

        var members = new Dictionary<string, Dictionary<string, StandardMember>>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, StandardMember> For(string owner)
        {
            if (!members.TryGetValue(owner, out var map))
            {
                members[owner] = map = new Dictionary<string, StandardMember>(StringComparer.OrdinalIgnoreCase);
            }

            return map;
        }

        foreach (var owner in ChildOrder(all))
        {
            var standard = StandardSchema.IsStandard(owner.Name);
            var map = For(owner.Name);
            foreach (var field in owner.Fields)
            {
                if (!field.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && !field.Name.EndsWith("__pc", StringComparison.OrdinalIgnoreCase) && !field.Name.EndsWith("__s", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                map.TryAdd(field.Name, new StandardMember(field.Name, StandardMemberKind.Field, ClrType(EffectiveType(field))));
                if (string.IsNullOrWhiteSpace(field.ReferenceTo))
                {
                    continue;
                }

                var parent = field.Name.Substring(0, field.Name.Length - 1) + "r";
                map.TryAdd(parent, new StandardMember(parent, StandardMemberKind.Parent, standard ? TypeOf(field.ReferenceTo) : "SObject") { Target = TypeOf(field.ReferenceTo) });
                if (string.IsNullOrWhiteSpace(field.RelationshipName))
                {
                    continue;
                }

                var child = field.RelationshipName.EndsWith("__r", StringComparison.OrdinalIgnoreCase) ? field.RelationshipName : field.RelationshipName + "__r";
                foreach (var target in field.ReferenceTo.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var parentType = TypeOf(target);
                    if (parentType != "SObject")
                    {
                        For(parentType).TryAdd(child, new StandardMember(child, StandardMemberKind.Children, "List<" + owner.Name + ">") { Target = owner.Name });
                    }
                }
            }
        }

        // The shared accessor serves receivers typed as SObject, such as Contact.Account.
        var shared = new Dictionary<string, StandardMember>(StringComparer.OrdinalIgnoreCase);
        var standardNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var extended = members.Where(pair => StandardSchema.IsStandard(pair.Key) && pair.Value.Count > 0).OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var member in extended.SelectMany(pair => pair.Value.Values))
        {
            standardNames.Add(member.Name);
            shared.TryAdd(member.Name, member);
        }

        foreach (var member in members.Where(pair => !StandardSchema.IsStandard(pair.Key)).SelectMany(pair => pair.Value.Values))
        {
            shared.TryAdd(member.Name, member);
        }

        var builder = new StringBuilder();
        builder.AppendLine("using Apex.System;");
        builder.AppendLine();
        builder.AppendLine("namespace Apex.SObjects;");
        builder.AppendLine();
        builder.AppendLine("internal static class MoxygenStandardFields");
        builder.AppendLine("{");
        builder.AppendLine("    internal static MoxygenSharedFields MoxygenFields(this SObject record) => new MoxygenSharedFields(record);");
        foreach (var pair in extended)
        {
            builder.AppendLine("    internal static Moxygen" + pair.Key + "Fields MoxygenFields(this " + pair.Key + " record) => new Moxygen" + pair.Key + "Fields(record);");
        }

        builder.AppendLine("}");
        EmitAccessor(builder, "MoxygenSharedFields", shared.Values);
        foreach (var pair in extended)
        {
            // Members of other objects stay reachable when a receiver is loosely typed.
            EmitAccessor(builder, "Moxygen" + pair.Key + "Fields", pair.Value.Values.Concat(shared.Values.Where(member => !pair.Value.ContainsKey(member.Name))));
        }

        var files = results.Where(result => result.Success).Select(result => result.OutputPath).ToList();
        new StandardFieldRewriter(members, shared, standardNames, known).Rewrite(files);
        return builder.ToString();
    }

    private static void EmitAccessor(StringBuilder builder, string name, IEnumerable<StandardMember> members)
    {
        const string access = "StandardCustomFieldAccess.";
        builder.AppendLine();
        builder.AppendLine("internal sealed class " + name);
        builder.AppendLine("{");
        builder.AppendLine("    private readonly SObject record;");
        builder.AppendLine("    internal " + name + "(SObject record) { this.record = record; }");
        foreach (var member in members.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase))
        {
            var key = "\"" + member.Name + "\"";
            var prefix = "    public " + member.Type + " " + member.Name;
            switch (member.Kind)
            {
                case StandardMemberKind.Parent:
                    builder.AppendLine(prefix + " { get => " + access + "Parent<" + member.Type + ">(record, " + key + "); set => record.AssignParent(" + key + ", value); }");
                    break;
                case StandardMemberKind.Children:
                    builder.AppendLine(prefix + " => " + access + "Children<" + member.Target + ">(record, " + key + ");");
                    break;
                default:
                    var get = "record.get(" + key + ")";
                    var getter = member.Type switch
                    {
                        "bool?" => access + "Flag(" + get + ") ?? false",
                        "decimal?" => access + "Number(" + get + ")",
                        "ID" => access + "Reference(" + get + ")",
                        "string" => access + "Text(" + get + ")",
                        _ => get + " as " + member.Type
                    };
                    builder.AppendLine(prefix + " { get => " + getter + "; set => record.put(" + key + ", value); }");
                    break;
            }
        }

        builder.AppendLine("}");
    }
}

internal enum StandardMemberKind { Field, Parent, Children }

internal sealed record StandardMember(string Name, StandardMemberKind Kind, string Type)
{
    public string Target { get; init; }
}
