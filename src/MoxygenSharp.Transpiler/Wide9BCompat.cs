using System.Text.RegularExpressions;
using Field = Apex.System.StandardCatalog.Field;

namespace MoxygenSharp.Transpiler;

internal static class Wide9BCompat
{
    // Without shipped metadata, only names that announce their absence mark a phantom object.
    public static bool AnnouncesAbsence(string name) =>
        Regex.IsMatch(name, @"^(Non_?Exist|Not_?Exist|Does_?Not_?Exist|Doesnt_?Exist|No_?Such|Bogus|Invalid_?Object|Unknown_?Object)", RegexOptions.IgnoreCase);
}

internal static partial class CatalogSchemaSupport
{
    private static readonly (string Object, string Field, string Type, string Target)[] LifeSciences =
    {
        ("MedicalInsight", "Content", "TEXTAREA", null),
        ("MedicalInsight", "SourceType", "PICKLIST", null),
        ("MedicalInsight", "ParentMedicalInsightId", "REFERENCE", "MedicalInsight"),
        ("Subject", "UsageType", "PICKLIST", null),
        ("Subject", "ParentSubjectId", "REFERENCE", "Subject"),
        ("Subject", "IsActive", "BOOLEAN", null),
        ("SubjectAssignment", "AssignmentId", "REFERENCE", "MedicalInsight"),
        ("SubjectAssignment", "SubjectId", "REFERENCE", "Subject"),
    };

    // Life Sciences Cloud objects, which the catalog lacks. Subject is too common a name to claim on its own.
    private static void AddLifeSciences(IReadOnlyList<string> sources)
    {
        if (!sources.Any(s => s != null && (s.Contains("MedicalInsight", StringComparison.OrdinalIgnoreCase) || s.Contains("SubjectAssignment", StringComparison.OrdinalIgnoreCase)))) return;
        foreach (var (o, f, t, target) in LifeSciences)
        {
            if (Lookup(o)?.Find(f) != null) continue;
            var e = Overlay(o);
            if (string.IsNullOrEmpty(e.Prefix)) e.Prefix = o == "MedicalInsight" ? "9Z1" : o == "Subject" ? "9Z2" : "9Z3";
            Put(e, new Field { Name = f, Type = t, ReferenceTo = target }, false);
        }
    }

    private static readonly Regex ResourceObject = new(@"""(?:sobject|type|entityApiName|objectApiName)""\s*:\s*""([A-Z][A-Za-z0-9]{2,60})""", RegexOptions.Compiled);

    // Mocked REST responses in static resources name objects that code looks up dynamically.
    private static void ActivateResourceObjects(IReadOnlyList<string> roots)
    {
        if (!project.Mentioned.Contains("getGlobalDescribe") && !project.Mentioned.Contains("describeSObjects")) return;
        var folders = roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateDirectories(r, "staticresources", SearchOption.AllDirectories)).Distinct();
        foreach (var file in folders.SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories)))
        {
            if (Path.GetExtension(file).ToLowerInvariant() is not (".json" or ".resource" or ".txt") || new FileInfo(file).Length > 4_000_000) continue;
            foreach (Match m in ResourceObject.Matches(File.ReadAllText(file)))
                if (Known(m.Groups[1].Value) is { } k && k == m.Groups[1].Value) project.Activate.Add(k);
        }
    }
}
