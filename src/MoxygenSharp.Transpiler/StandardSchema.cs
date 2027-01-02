using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Compile-time view of the runtime's standard object catalog, read from the
// embedded SchemaCatalog source.
internal static partial class StandardSchema
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, (string Type, string Relationship, string Target)> Fields = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> Parents = new(StringComparer.OrdinalIgnoreCase);

    static StandardSchema()
    {
        using var stream = typeof(StandardSchema).Assembly.GetManifestResourceStream("SchemaCatalog.source");
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd() + CorpusApiSupport.GeneratedSchemaSource();
        foreach (Match match in Regex.Matches(source, @"RegisterStandard\(""(\w+)"""))
        {
            Names[match.Groups[1].Value] = match.Groups[1].Value;
        }

        foreach (Match match in Regex.Matches(source, @"Field\((?:""(\w+)""|objectName), ""(\w+)"", DisplayType\.(\w+)(?:, ""(\w+)"", ""([\w,]+)"")?"))
        {
            var owner = match.Groups[1].Success ? match.Groups[1].Value : "*";
            var name = match.Groups[2].Value;
            var relationship = match.Groups[4].Success ? match.Groups[4].Value : null;
            var target = match.Groups[5].Success ? match.Groups[5].Value : null;
            Remember(owner, name);
            Remember(owner, relationship);
            Fields.TryAdd(owner + "." + name, (match.Groups[3].Value, relationship, target));
            if (relationship != null && !target.Contains(','))
            {
                Parents.TryAdd(owner + "." + relationship, target);
            }
        }
    }

    public static string Canonical(string name) => name != null && Names.TryGetValue(name, out var canonical) ? canonical : CatalogSchemaSupport.Canonical(name);

    public static bool IsStandard(string name) =>
        Canonical(name) != null || string.Equals(name, "Activity", StringComparison.OrdinalIgnoreCase);

    public static IEnumerable<string> Targets(string folder) =>
        string.Equals(folder, "Activity", StringComparison.OrdinalIgnoreCase)
            ? new[] { "Task", "Event" }
            : Canonical(folder) is { } name ? new[] { name } : Array.Empty<string>();

    public static string Parent(string owner, string relationship) =>
        Parents.TryGetValue(owner + "." + relationship, out var target) || Parents.TryGetValue("*." + relationship, out target) ? target : CatalogSchemaSupport.ParentOf(owner, relationship);

    public static string SummaryType(string owner, string field)
    {
        if (owner == null || !IsStandard(owner))
        {
            return null;
        }

        if (!Fields.TryGetValue(owner + "." + field, out var info) && !Fields.TryGetValue("*." + field, out info))
        {
            info.Type = CatalogSchemaSupport.TypeOfField(CatalogSchemaSupport.ApiFor(owner), field);
        }

        return info.Type switch
        {
            "DATE" => "Date",
            "DATETIME" => "DateTime",
            _ => null
        };
    }
}
