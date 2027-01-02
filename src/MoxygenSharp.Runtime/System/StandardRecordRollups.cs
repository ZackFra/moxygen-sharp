namespace Apex.System;

// Field normalization, derived fields and parent rollups of standard records.
internal static partial class StandardRecordDefaults
{
    private static SObject Ref(SObject r, string f) => CorpusApiRuntime.Stored(DataCompatRuntime.AsId(r.GetStoredField(f)));

    private static bool Is(object a, ID b) => DataCompatRuntime.AsId(a) is { } id && id.to15() == b.to15();

    // Saved text loses surrounding whitespace and email addresses are lowercased.
    internal static void Normalize(SObject r)
    {
        List<(string, string)> edits = null;
        foreach (var pair in r.FlatFields)
        {
            if (pair.Value is not string text || text.Length == 0) continue;
            var padded = char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1]);
            var email = text.Contains('@') && text.Any(char.IsUpper);
            if (!padded && !email) continue;
            var type = FormulaRuntime.FlowField(r.ApiName, pair.Key)?.getType();
            if (type is not (DisplayType.STRING or DisplayType.TEXTAREA or DisplayType.EMAIL or DisplayType.PHONE or DisplayType.URL or DisplayType.PICKLIST)) continue;
            var value = text.Trim();
            if (type == DisplayType.EMAIL) value = value.ToLowerInvariant();
            if (value != text) (edits ??= new()).Add((pair.Key, value));
        }
        if (edits != null) foreach (var (k, v) in edits) r.PutInternal(k, v);
    }

    internal static void FixInsertErrors<T>(List<T> results) where T : Database.SaveResult
    {
        if (results == null) return;
        foreach (var result in results)
        {
            if (result == null || result.isSuccess() || result.errors == null) continue;
            foreach (var e in result.errors)
                if (e?.message == "Record already exists")
                {
                    e.statusCode = StatusCode.INVALID_FIELD_FOR_INSERT_UPDATE;
                    e.message = "cannot specify Id in an insert call";
                    e.AddField("Id");
                }
        }
    }

    private static readonly (string Owner, string Field, int Max, string Label)[] Lengths =
    {
        ("Contact", "LastName", 80, "Last Name"), ("Contact", "FirstName", 40, "First Name"),
        ("Lead", "LastName", 80, "Last Name"), ("Lead", "FirstName", 40, "First Name"),
        ("Lead", "Company", 255, "Company"), ("Opportunity", "Name", 120, "Opportunity Name"),
        ("Campaign", "Name", 80, "Campaign Name"), ("Product2", "Name", 255, "Product Name"), ("User", "Alias", 8, "Alias"),
    };

    internal static Database.Error TooLong(SObject r)
    {
        foreach (var (owner, field, max, label) in Lengths.Concat(MoreLengths))
        {
            if (owner != r.ApiName || r.GetStoredField(field) is not string text || text.Length <= max || text.Trim().Length <= max) continue;
            if (r.getOptions()?.AllowFieldTruncation == true) { r.put(field, text.Trim().Substring(0, max)); continue; }
            var error = new Database.Error { statusCode = StatusCode.STRING_TOO_LONG, message = label + ": data value too large: " + text + " (max length=" + max + ")" };
            error.AddField(field);
            return error;
        }
        return null;
    }

    private static void Copy(SObject from, SObject to, string source, string target = null)
    {
        if (from?.GetStoredField(source) is { } v) Put(to, target ?? source, v);
    }

    internal static void MapLead(SObject lead, SObject to)
    {
        if (lead == null) return;
        var (same, address) = to.ApiName switch
        {
            "Account" => ("Phone Fax Website Industry AnnualRevenue NumberOfEmployees Rating Ownership", "Billing"),
            "Contact" => ("Salutation FirstName MiddleName Suffix Email Phone MobilePhone Fax Title LeadSource HasOptedOutOfEmail HasOptedOutOfFax DoNotCall", "Mailing"),
            _ => ("LeadSource", (string)null),
        };
        foreach (var f in same.Split(' ')) Copy(lead, to, f);
        if (address != null) foreach (var f in new[] { "Street", "City", "State", "PostalCode", "Country" }) Copy(lead, to, f, address + f);
    }

    private static void Member(SObject r)
    {
        var campaign = DataCompatRuntime.AsId(r.GetStoredField("CampaignId"));
        var statuses = campaign == null ? Array.Empty<SObject>() : CorpusApiRuntime.All("CampaignMemberStatus").Where(s => Is(s.GetStoredField("CampaignId"), campaign)).ToArray();
        var chosen = statuses.FirstOrDefault(s => GeneratedFieldAccess.Flag(s.GetStoredField("IsDefault")) == true);
        KnownMemberStatus(r, campaign, statuses);
        Fill(r, "Status", chosen == null ? "Sent" : Str(chosen, "Label"));
        var status = Str(r, "Status");
        var match = statuses.FirstOrDefault(s => string.Equals(Str(s, "Label"), status, StringComparison.OrdinalIgnoreCase));
        Put(r, "HasResponded", match != null ? GeneratedFieldAccess.Flag(match.GetStoredField("HasResponded")) == true : string.Equals(status, "Responded", StringComparison.OrdinalIgnoreCase));
        if (GeneratedFieldAccess.Flag(r.GetStoredField("HasResponded")) == true) Fill(r, "FirstRespondedDate", Date.today());
        var source = Ref(r, "ContactId") ?? Ref(r, "LeadId");
        if (source == null) return;
        var lead = source.ApiName == "Lead";
        Put(r, "Type", source.ApiName);
        Put(r, "LeadOrContactId", source.Id);
        foreach (var f in "Name Salutation FirstName LastName Email Phone MobilePhone Fax Title LeadSource HasOptedOutOfEmail HasOptedOutOfFax DoNotCall".Split(' '))
            Put(r, f, source.GetStoredField(f));
        foreach (var f in new[] { "Street", "City", "State", "PostalCode", "Country" }) Put(r, f, source.GetStoredField(lead ? f : "Mailing" + f));
        var account = lead ? source : Ref(source, "AccountId");
        Put(r, "CompanyOrAccount", account == null ? null : account.GetStoredField(lead ? "Company" : "Name"));
    }

    private static void EventTimes(SObject r)
    {
        if (GeneratedFieldAccess.Flag(r.GetStoredField("IsAllDayEvent")) == true && GeneratedFieldAccess.Day(r.GetStoredField("ActivityDate")) is { } day)
        {
            var start = Datetime.newInstanceGmt(day.year(), day.month(), day.day());
            var minutes = GeneratedFieldAccess.Int(r.GetStoredField("DurationInMinutes")) ?? 1440;
            Put(r, "DurationInMinutes", minutes);
            Put(r, "StartDateTime", start);
            var last = global::System.Math.Max(0, (minutes + 1439) / 1440 - 1);
            Put(r, "EndDateTime", start.addDays(last));
            Put(r, "EndDate", day.addDays(last));
            return;
        }
        if (GeneratedFieldAccess.Stamp(r.GetStoredField("EndDateTime")) is { } end) Put(r, "EndDate", end.date());
    }

    private static string ParentField(string type) => type switch
    {
        "OpportunityLineItem" => "OpportunityId",
        "CampaignMember" => "CampaignId",
        "QuoteLineItem" => "QuoteId",
        _ => null,
    };

    internal static HashSet<ID> Parents(IEnumerable<SObject> records)
    {
        HashSet<ID> parents = null;
        if (records == null) return null;
        foreach (var r in records)
            if (ParentField(r?.ApiName) is { } f && DataCompatRuntime.AsId((CorpusApiRuntime.Stored(r.Id) ?? r).GetStoredField(f)) is { } p) (parents ??= new()).Add(p);
        return parents;
    }

    internal static void Refresh(HashSet<ID> parents)
    {
        if (parents == null) return;
        var groups = new Dictionary<string, List<SObject>>();
        foreach (var p in parents) groups[p.to15()] = new();
        foreach (var (type, f) in new[] { ("OpportunityLineItem", "OpportunityId"), ("CampaignMember", "CampaignId"), ("QuoteLineItem", "QuoteId") })
            foreach (var child in CorpusApiRuntime.All(type))
                if (DataCompatRuntime.AsId(child.GetStoredField(f)) is { } p && groups.TryGetValue(p.to15(), out var list)) list.Add(child);
        foreach (var p in parents)
        {
            if (CorpusApiRuntime.Stored(p) is not { } parent || CorpusApiRuntime.IsDeleted(p)) continue;
            var kids = groups[p.to15()];
            if (parent.ApiName == "Quote") { RefreshQuote(parent, kids); continue; }
            if (parent.ApiName == "Campaign")
            {
                Put(parent, "NumberOfContacts", kids.Count(k => k.GetStoredField("ContactId") != null));
                Put(parent, "NumberOfLeads", kids.Count(k => k.GetStoredField("LeadId") != null));
                Put(parent, "NumberOfResponses", kids.Count(k => GeneratedFieldAccess.Flag(k.GetStoredField("HasResponded")) == true));
                continue;
            }
            Put(parent, "HasOpportunityLineItem", kids.Count > 0);
            Put(parent, "Amount", kids.Sum(k => GeneratedFieldAccess.Number(k.GetStoredField("TotalPrice")) ?? 0m) + 0.00m);
            Put(parent, "TotalOpportunityQuantity", kids.Sum(k => GeneratedFieldAccess.Number(k.GetStoredField("Quantity")) ?? 0m) + 0.00m);
            if (kids.Count > 0 && Ref(kids[0], "PricebookEntryId") is { } entry) Fill(parent, "Pricebook2Id", entry.GetStoredField("Pricebook2Id"));
            Stage(parent, parent, false);
        }
    }

    private static void Line(SObject r)
    {
        var parent = Ref(r, "OpportunityId");
        var product = Ref(r, "Product2Id");
        if (parent != null && product != null) Put(r, "Name", Str(parent, "Name") + " " + Str(product, "Name"));
        Copy(product, r, "ProductCode");
        if (GeneratedFieldAccess.Number(r.GetStoredField("UnitPrice")) is { } unit && GeneratedFieldAccess.Number(r.GetStoredField("Quantity")) is { } q) Put(r, "Subtotal", unit * q);
    }
}
