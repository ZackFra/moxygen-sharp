using System.Text.RegularExpressions;

namespace Apex.System;

public static class Wide9BCompat
{
    // A doubled comparison operator (==, =>) is a QueryException in Salesforce.
    public static bool DoubledOperator(string query) =>
        query != null && query.Contains('=') && Regex.IsMatch(DataCompatRuntime.Mask(query), @"[=<>!]\s*=");

    // Activity formulas expose IsTask, which is not a field of Task or Event.
    internal static string ActivityFormula(string formula, string objectName)
    {
        if (formula == null || objectName is not ("Task" or "Event")) return formula;
        var task = objectName == "Task";
        if (!formula.Contains("istask", StringComparison.OrdinalIgnoreCase) && (task || !formula.Contains("isclosed", StringComparison.OrdinalIgnoreCase))) return formula;
        return Regex.Replace(formula, @"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|(?<![\w.$])(?:IsTask|IsClosed)(?![\w.(])",
            m => m.Value[0] is '"' or '\'' ? m.Value : !task ? "FALSE" : m.Value.Equals("IsTask", StringComparison.OrdinalIgnoreCase) ? "TRUE" : m.Value, RegexOptions.IgnoreCase);
    }

    internal static string CascadeField(string child) =>
        string.Equals(child, "ContentVersion", StringComparison.OrdinalIgnoreCase) ? "ContentDocumentId" : null;

    // Contact.ReportsToId must not close a loop, counting earlier rows of the same update.
    internal static Database.Error CheckReportsTo(SObject record, IList<SObject> batch, bool[] inserting, int index)
    {
        if (record?.ApiName != "Contact" || inserting[index] || record.Id == null) return null;
        var up = DataCompatRuntime.AsId(record.GetStoredField("ReportsToId"));
        if (up == null) return null;
        var self = record.Id.to15();
        if (up.to15() == self) return Cycle("A contact can’t report to itself.");
        for (var hops = 0; up != null && hops < 100; hops++)
        {
            var key = up.to15();
            if (key == self) return Cycle("The record you selected is already subordinate to this contact.");
            SObject next = null;
            for (var i = index - 1; i >= 0 && next == null; i--)
                if (batch[i] is { ApiName: "Contact", Id: { } id } other && id.to15() == key && other.isSet("ReportsToId")) next = other;
            next ??= CorpusApiRuntime.Stored(up);
            up = DataCompatRuntime.AsId(next?.GetStoredField("ReportsToId"));
        }
        return null;
    }

    private static Database.Error Cycle(string message)
    {
        var e = new Database.Error { statusCode = StatusCode.CIRCULAR_DEPENDENCY, message = message };
        e.AddField("ReportsToId");
        return e;
    }
}

public partial class AggregateResult
{
    // The Id column is the one an AggregateResult exposes directly.
    public ID Id => DataCompatRuntime.AsId(UserGet("Id"));
    public ID id => Id;
    public ID ID => Id;
}

public partial class SelectOption
{
    public override bool Equals(object obj) =>
        obj is SelectOption o && value == o.value && label == o.label && disabled == o.disabled;
    public override int GetHashCode() => HashCode.Combine(value, label, disabled);
    public static bool operator ==(SelectOption a, SelectOption b) => Equals(a, b);
    public static bool operator !=(SelectOption a, SelectOption b) => !Equals(a, b);
}

public static partial class RecipesCompat
{
    private static readonly (string Name, string Label, bool Accessible)[] StandardApps =
    {
        ("Platform", "Platform", false), ("Sales", "Sales", true), ("Service", "Service", true),
        ("Marketing", "Marketing CRM Classic", true), ("ServiceConsole", "Sample Console", false),
        ("AppLauncher", "App Launcher", true), ("Community", "Community", true)
    };

    // Every org lists its standard apps after the project's own.
    private static void SeedStandardApps(int n)
    {
        foreach (var (name, label, accessible) in StandardApps)
        {
            if (Apps.ContainsKey(name)) continue;
            n++;
            Put("AppMenuItem", Prefix("AppMenuItem"), n, ("Name", name), ("Label", label), ("ApplicationId", ID.valueOf("02u" + n.ToString("000000000000"))),
                ("Type", "TabSet"), ("SortOrder", n), ("IsVisible", true), ("IsAccessible", accessible));
        }
    }
}
