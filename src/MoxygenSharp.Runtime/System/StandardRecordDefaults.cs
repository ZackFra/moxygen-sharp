namespace Apex.System;

// Defaults and derived fields Salesforce fills in when standard records are saved.
internal static partial class StandardRecordDefaults
{
    private static readonly Dictionary<string, string> Stages = new();

    internal static void Reset() => Stages.Clear();

    internal static readonly Dictionary<string, decimal> StageProbability = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Prospecting"] = 10, ["Qualification"] = 10, ["Needs Analysis"] = 20, ["Value Proposition"] = 50,
        ["Id. Decision Makers"] = 60, ["Perception Analysis"] = 70, ["Proposal/Price Quote"] = 75, ["Negotiation/Review"] = 90,
    };

    internal static bool Handles(SObject r) => r?.ApiName is "Opportunity" or "Lead" or "Case" or "Task" or "Event" or "Campaign" or "Product2" or "Pricebook2" or "Contract" or "CampaignMember" or "Asset" or "Note" or "Attachment";

    private static void Put(SObject r, string f, object v)
    {
        if (v == null && r.GetStoredField(f) == null) return;
        if (FormulaRuntime.FlowField(r.ApiName, f) != null) r.PutInternal(f, v);
    }

    private static void Fill(SObject r, string f, object v)
    {
        if (v != null && r.GetStoredField(f) == null) Put(r, f, v);
    }

    private static void Flags(SObject r, params string[] names)
    {
        foreach (var n in names) Fill(r, n, false);
    }

    private static void Pick(SObject r, string f, string fallback)
    {
        if (r.GetStoredField(f) != null || FormulaRuntime.FlowField(r.ApiName, f) is not { } field) return;
        var value = field.getDefaultValue() as string;
        if (value == null && !StandardValueSets.TryDeclaredDefault(field.Definition, out _))
        {
            var values = field.getPicklistValues();
            if (values == null || values.size() == 0 || values.Any(v => string.Equals(v.getValue(), fallback, StringComparison.OrdinalIgnoreCase))) value = fallback;
        }
        Fill(r, f, value);
    }

    private static string Str(SObject r, string f) => GeneratedFieldAccess.Text(r.GetStoredField(f));

    private static bool? Declared(string owner, string field, string value, string flag) => StandardValueSets.DeclaredEntry(owner, field, value)?.Flag(flag);

    internal static void Defaults(SObject r)
    {
        switch (r?.ApiName)
        {
            case "Lead":
                Pick(r, "Status", "Open - Not Contacted");
                Flags(r, "IsConverted");
                Fill(r, "IsUnreadByOwner", true);
                break;
            case "Case":
                Pick(r, "Status", "New");
                Pick(r, "Priority", "Medium");
                Flags(r, "IsEscalated", "IsStopped");
                break;
            case "Task":
                Pick(r, "Status", "Not Started");
                Pick(r, "Priority", "Normal");
                Fill(r, "TaskSubtype", "Task");
                Flags(r, "IsReminderSet", "IsRecurrence", "IsArchived");
                break;
            case "Event":
                Fill(r, "EventSubtype", "Event");
                Fill(r, "ShowAs", "Busy");
                Flags(r, "IsGroupEvent", "IsChild", "IsAllDayEvent", "IsPrivate", "IsReminderSet", "IsRecurrence", "IsArchived");
                break;
            case "Opportunity":
                Flags(r, "IsPrivate", "HasOpportunityLineItem", "HasOpenActivity", "HasOverdueTask");
                break;
            case "Campaign":
                Pick(r, "Status", "Planned");
                Flags(r, "IsActive");
                Fill(r, "NumberOfContacts", 0); Fill(r, "NumberOfLeads", 0); Fill(r, "NumberOfResponses", 0);
                break;
            case "Product2":
                Flags(r, "IsActive", "IsArchived");
                break;
            case "Pricebook2":
                Flags(r, "IsActive", "IsStandard");
                break;
            case "Asset": Flags(r, "IsCompetitorProduct", "IsInternal"); break;
            case "Note": case "Attachment": Flags(r, "IsPrivate"); break;
            case "Contract":
                Pick(r, "Status", "Draft");
                break;
        }
    }

    internal static void AfterSave(SObject record, SObject stored, bool updating)
    {
        SideEffects(record, stored, updating);
        QuoteSaved(record, stored, updating);
        if (stored.ApiName == "OpportunityLineItem")
        {
            Line(stored);
            return;
        }
        if (!Handles(stored)) return;
        var fresh = !updating || (stored.ApiName == "Opportunity" && stored.GetStoredField("IsWon") == null && stored.GetStoredField("IsClosed") == null);
        if (fresh) Defaults(stored);
        Derive(stored, record, fresh);
        if (stored.ApiName == "Opportunity" && stored.Id != null && !fresh) StageMoved(stored);
        if (stored.ApiName == "Opportunity" && stored.Id != null) Stages[stored.Id.to15()] = Str(stored, "StageName");
    }

    internal static void Derive(SObject r, SObject record, bool fresh)
    {
        switch (r?.ApiName)
        {
            case "Opportunity":
                Stage(r, record, fresh);
                break;
            case "Task":
                var priority = Str(r, "Priority") ?? "";
                Put(r, "IsHighPriority", Declared("Task", "Priority", priority, "highPriority") ?? priority.Contains("high", StringComparison.OrdinalIgnoreCase));
                if (Declared("Task", "Status", Str(r, "Status"), "closed") is { } done) Put(r, "IsClosed", done);
                if (GeneratedFieldAccess.Flag(r.GetStoredField("IsClosed")) == true) Fill(r, "CompletedDateTime", Datetime.now());
                else Put(r, "CompletedDateTime", null);
                break;
            case "Case":
                var contact = Ref(r, "ContactId");
                foreach (var (a, b) in new[] { ("Email", "ContactEmail"), ("Phone", "ContactPhone"), ("MobilePhone", "ContactMobile"), ("Fax", "ContactFax") })
                    Put(r, b, contact?.GetStoredField(a));
                if (Declared("Case", "Status", Str(r, "Status"), "closed") is { } shut)
                {
                    Put(r, "IsClosed", shut);
                    if (shut) Fill(r, "ClosedDate", Datetime.now());
                }
                if (GeneratedFieldAccess.Flag(r.GetStoredField("IsClosed")) == false) Put(r, "ClosedDate", null);
                break;
            case "Event": EventTimes(r); break;
            case "CampaignMember": Member(r); break;
            case "Asset":
                if (r.Id != null) Put(r, "RootAssetId", Ref(r, "ParentId") is { } up ? up.GetStoredField("RootAssetId") ?? up.Id : r.Id);
                break;
            case "Contract":
                if (Str(r, "Status") is { Length: > 0 } status)
                    Put(r, "StatusCode", status.Contains("activ", StringComparison.OrdinalIgnoreCase) && !status.Contains("inactiv", StringComparison.OrdinalIgnoreCase) ? "Activated"
                        : status.Contains("approv", StringComparison.OrdinalIgnoreCase) ? "InApproval" : "Draft");
                break;
        }
    }

    private static void Stage(SObject r, SObject record, bool fresh)
    {
        if (GeneratedFieldAccess.Day(r.GetStoredField("CloseDate")) is { } close)
        {
            var quarter = (close.month() - 1) / 3 + 1;
            Put(r, "FiscalYear", close.year());
            Put(r, "FiscalQuarter", quarter);
            Put(r, "Fiscal", close.year() + " " + quarter);
        }
        var stage = Str(r, "StageName");
        if (string.IsNullOrEmpty(stage)) return;
        var moved = fresh || record == null || r.Id == null || !Stages.TryGetValue(r.Id.to15(), out var before) || !string.Equals(before, stage, StringComparison.OrdinalIgnoreCase);
        if (moved)
        {
            bool Has(string s) => stage.Contains(s, StringComparison.OrdinalIgnoreCase);
            var entry = StandardValueSets.DeclaredEntry("Opportunity", "StageName", stage);
            var known = entry != null || StageProbability.ContainsKey(stage) || stage.Equals("Closed Won", StringComparison.OrdinalIgnoreCase) || stage.Equals("Closed Lost", StringComparison.OrdinalIgnoreCase);
            var won = entry?.Flag("won") ?? Has("won");
            var closed = entry?.Flag("closed") ?? (won || Has("closed") || Has("lost"));
            var category = entry?.Get("forecastCategory") ?? (won ? "Closed" : closed || !known ? "Omitted" : "Pipeline");
            var probability = decimal.TryParse(entry?.Get("probability"), global::System.Globalization.NumberStyles.Number, global::System.Globalization.CultureInfo.InvariantCulture, out var p) ? p
                : won ? 100m : StageProbability.TryGetValue(stage, out var d) ? d : category == "Omitted" ? 0m : 10m;
            Put(r, "IsWon", won);
            Put(r, "IsClosed", closed);
            if (record?.GetStoredField("Probability") == null) Put(r, "Probability", probability);
            if (record?.GetStoredField("ForecastCategoryName") == null)
            {
                Put(r, "ForecastCategory", category);
                Put(r, "ForecastCategoryName", category is "BestCase" ? "Best Case" : category is "Forecast" ? "Commit" : category);
            }
        }
        var amount = GeneratedFieldAccess.Number(r.GetStoredField("Amount"));
        var chance = GeneratedFieldAccess.Number(r.GetStoredField("Probability"));
        Put(r, "ExpectedRevenue", amount != null && chance != null ? global::System.Math.Round(amount.Value * chance.Value / 100m, 2) + 0.00m : null);
    }
}
