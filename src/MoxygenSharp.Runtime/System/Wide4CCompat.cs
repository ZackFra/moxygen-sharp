namespace Apex.System;

public partial class SelectOption : IComparable
{
    // List<SelectOption>.sort() orders by label, then by value.
    public int CompareTo(object other)
    {
        if (other is not SelectOption option) return 1;
        var byLabel = string.CompareOrdinal(label ?? "", option.label ?? "");
        return byLabel != 0 ? byLabel : string.CompareOrdinal(value ?? "", option.value ?? "");
    }
}

internal static partial class SformulaHost
{
    // ISPICKVAL(field, "") is true in Salesforce when the picklist is blank.
    private const string Wide4CAdapter = @"
if (moxygenSformulaInternals) {
  var moxygenIsPickval = moxygenSformulaInternals.context.ISPICKVAL;
  moxygenSformulaInternals.context.ISPICKVAL = function (v, s) {
    if ((v == null || v === '') && s === '') { return true; }
    return moxygenIsPickval(v, s);
  };
}
";
}

public partial class DescribeFieldResult
{
    // Out-of-the-box defaults of the standard status picklists.
    private object StandardPicklistDefault()
    {
        if (field.Type != DisplayType.PICKLIST || field.ObjectName == null || field.ObjectName.Contains("__")) return null;
        return (field.ObjectName, field.Name) switch
        {
            ("Task", "Status") => "Not Started",
            ("Task", "Priority") => "Normal",
            ("Case", "Status") => "New",
            ("Case", "Priority") => "Medium",
            ("Lead", "Status") => "Open - Not Contacted",
            _ => null,
        };
    }
}

public partial class DescribeSObjectResult
{
    // Task and Event share the child relationship name of an Activity lookup.
    // Lookups by name resolve to Task, whichever object was registered first.
    private void InsertChildRelationship(ChildRelationship child)
    {
        var name = child.getRelationshipName();
        if (name.EndsWith("__r", StringComparison.OrdinalIgnoreCase) && child.getChildSObject()?.ToString() == "Task")
        {
            var at = children.FindIndex(c => string.Equals(c.getRelationshipName(), name, StringComparison.OrdinalIgnoreCase)
                && c.getChildSObject()?.ToString() == "Event");
            if (at >= 0) { children.Insert(at, child); return; }
        }
        children.Add(child);
    }
}

internal static class Wide4CDerived
{
    // Contract.EndDate follows from StartDate and ContractTerm (months).
    internal static void Derive(SObject record)
    {
        if (record?.ApiName != "Contract") return;
        var start = GeneratedFieldAccess.Day(record.GetStoredField("StartDate"));
        var term = GeneratedFieldAccess.Int(record.GetStoredField("ContractTerm"));
        if (start == null || term is not (> 0 and < 100000)) return;
        // When the target month is too short for the start day, the contract ends on that month's last day.
        var next = start.addMonths(term.Value);
        record.put("EndDate", next.day() < start.day() ? next : next.addDays(-1));
    }

    internal static void AfterSave(SObject record, ID id)
    {
        switch (record.ApiName)
        {
            case "Contract":
                Derive(CorpusApiRuntime.Stored(id));
                return;
            case "Quote":
                var quote = CorpusApiRuntime.Stored(id);
                if (quote != null && quote.GetStoredField("IsSyncing") == null) quote.put("IsSyncing", false);
                return;
            case "Opportunity":
                // Quote.IsSyncing mirrors Opportunity.SyncedQuoteId.
                if (!record.isSet("SyncedQuoteId")) return;
                var synced = DataCompatRuntime.AsId(CorpusApiRuntime.Stored(id)?.GetStoredField("SyncedQuoteId"));
                foreach (var other in CorpusApiRuntime.All("Quote"))
                {
                    if (DataCompatRuntime.AsId(other.GetStoredField("OpportunityId"))?.ToString() != id?.ToString()) continue;
                    other.put("IsSyncing", synced != null && other.Id?.ToString() == synced.ToString());
                }
                return;
        }
    }
}
