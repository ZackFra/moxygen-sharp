using System.Text.RegularExpressions;

namespace Apex.System;

internal static partial class FieldConstraints
{
    // Restricted picklist values must also suit the record type and the controlling field.
    private static Database.Error UnavailableChoice(SObject record, SObject prior, DescribeFieldResult field, string[] choices)
    {
        var name = field.getName();
        var typeId = (record.isSet("RecordTypeId") ? record : prior)?.GetStoredField("RecordTypeId")?.ToString();
        if (typeId != null && RecordTypeCatalog.PicklistFor(RecordTypeCatalog.Find(record.ApiName, typeId), name) is { Values.Length: > 0 } assigned)
        {
            var allowed = new HashSet<string>(assigned.Values.Select(v => v.Value), StringComparer.OrdinalIgnoreCase);
            var entries = field.getPicklistValues().ToList();
            // Metadata that names none of the field's values is not trusted.
            if (entries.Any(e => allowed.Contains(e.getValue())))
                foreach (var choice in choices)
                {
                    var entry = entries.FirstOrDefault(e => string.Equals(e.getValue(), choice, StringComparison.OrdinalIgnoreCase));
                    if (entry != null && !allowed.Contains(entry.getValue()) && !allowed.Contains(global::System.Net.WebUtility.UrlDecode(entry.getValue())))
                        return Unavailable(entry.getLabel(), name);
                }
        }

        var controller = field.DependencyController();
        if (controller == null) return null;
        var key = controller.getName();
        var current = (record.isSet(key) ? record : prior)?.GetStoredField(key);
        string controlling;
        if (controller.getType() == DisplayType.BOOLEAN) controlling = current is true ? "checked" : "unchecked";
        else if (controller.getType() == DisplayType.PICKLIST) controlling = current as string;
        else return null;
        foreach (var choice in choices)
            if (!field.AllowsController(choice, controlling, controller.getType() == DisplayType.BOOLEAN)) return Unavailable(choice, name);
        return null;
    }

    private static Database.Error Unavailable(string value, string field) =>
        Error(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, "bad value for restricted picklist field: " + value, field);
}

public partial class DescribeFieldResult
{
    // A literal percent default is written as a fraction.
    internal object StoredDefault()
    {
        var value = LiteralDefault();
        return value is decimal fraction && @field.Type == DisplayType.PERCENT && Metadata?.DefaultValue != null ? fraction * 100 : value;
    }

    internal DescribeFieldResult DependencyController() =>
        string.IsNullOrWhiteSpace(@field.ControllingField) || @field.PicklistDependencyControllers == null
        || @field.PicklistDependencyControllers.All(string.IsNullOrEmpty) ? null : getController()?.getDescribe();

    internal bool AllowsController(string value, string controlling, bool flag)
    {
        var index = Array.FindIndex(@field.PicklistValues ?? Array.Empty<string>(), v => string.Equals(v, value, StringComparison.OrdinalIgnoreCase));
        if (index < 0 || index >= @field.PicklistDependencyControllers.Length) return true;
        if (string.IsNullOrEmpty(controlling)) return false;
        var other = !flag ? controlling : controlling == "checked" ? "true" : "false";
        return (@field.PicklistDependencyControllers[index] ?? "").Split('\u001f', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(c => string.Equals(c, controlling, StringComparison.OrdinalIgnoreCase) || string.Equals(c, other, StringComparison.OrdinalIgnoreCase));
    }
}

internal static partial class RollupRuntime
{
    // Comma-separated filter values are alternatives.
    private static bool? MatchesAny(SObject child, RollupFilter filter)
    {
        var value = filter.Value;
        if (value == null || value.IndexOf(',') < 0 || string.IsNullOrWhiteSpace(filter.Operation)) return null;
        var op = filter.Operation.Trim().ToLowerInvariant();
        if (op is not ("equals" or "notequal" or "contains" or "startswith")) return null;
        var type = Describe(child?.ApiName, filter.FieldName)?.getType();
        if (type is not (DisplayType.PICKLIST or DisplayType.STRING or DisplayType.EMAIL or DisplayType.PHONE or DisplayType.URL or DisplayType.TEXTAREA or DisplayType.COMBOBOX)) return null;
        var positive = op == "notequal" ? "equals" : filter.Operation;
        var any = SplitFilter(value).Any(v => MatchesFilter(child, new RollupFilter(filter.FieldName, positive, v)));
        return op == "notequal" ? !any : any;
    }

    private static IEnumerable<string> SplitFilter(string value)
    {
        foreach (Match m in Regex.Matches(value, "(?:\"[^\"]*\"|[^,])*(?:,|$)"))
        {
            if (m.Length == 0) { if (value.EndsWith(',')) yield return ""; yield break; }
            var part = m.Value.TrimEnd(',').Trim();
            yield return part.Length >= 2 && part[0] == '"' && part[^1] == '"' ? part[1..^1] : part;
        }
    }
}
