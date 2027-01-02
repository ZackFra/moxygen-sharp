using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Custom __ChangeEvent objects referenced by the project's code.
public static partial class CustomObjectSupport
{
    private static readonly Regex ChangeEventUse = new(@"\b([A-Za-z][A-Za-z0-9_]*?)__ChangeEvent\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    internal static bool IsChangeEvent(string name) => name.EndsWith("__ChangeEvent", StringComparison.OrdinalIgnoreCase);

    internal static void AddChangeEvents(List<CustomObject> objects, IEnumerable<string> sources)
    {
        var stems = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var src in sources)
        {
            if (src == null || !src.Contains("__ChangeEvent", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (Match m in ChangeEventUse.Matches(SourceScanner.Mask(src, false))) stems.Add(m.Groups[1].Value);
        }
        foreach (var stem in stems)
        {
            var parent = objects.FirstOrDefault(o => o.Name.Equals(stem + "__c", StringComparison.OrdinalIgnoreCase));
            if (parent == null || objects.Any(o => o.Name.Equals(stem + "__ChangeEvent", StringComparison.OrdinalIgnoreCase))) continue;
            var change = new CustomObject { Name = parent.Name[..^1] + "ChangeEvent" };
            foreach (var f in parent.Fields)
            {
                // Formula fields are not part of change events.
                if (!string.IsNullOrWhiteSpace(f.Formula)) continue;
                var type = EffectiveType(f);
                change.Fields.Add(new CustomField
                {
                    Name = f.Name, Type = type is "MasterDetail" ? "Lookup" : type is "AutoNumber" ? "Text" : type,
                    ReferenceTo = f.ReferenceTo, PicklistValues = f.PicklistValues, PicklistLabels = f.PicklistLabels, Scale = f.Scale
                });
            }
            objects.Add(change);
        }
    }

    internal static string ChangeEventMembers(CustomObject custom) => IsChangeEvent(custom.Name)
        ? "    public Apex.System.EventBus.ChangeEventHeader ChangeEventHeader { get => get(\"ChangeEventHeader\") as Apex.System.EventBus.ChangeEventHeader; set => put(\"ChangeEventHeader\", value); }\n"
        : "";
}
