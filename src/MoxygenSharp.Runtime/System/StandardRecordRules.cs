namespace Apex.System;

// Integrity rules and side effects of standard records.
internal static partial class StandardRecordDefaults
{
    private static Database.Error Err(string code, string message, string field = null)
    {
        var e = new Database.Error { statusCode = code, message = message };
        if (field != null) e.AddField(field);
        return e;
    }

    private static bool Same(SObject a, SObject b, string f) => DataCompatRuntime.AsId(a.GetStoredField(f)) is { } id && Is(b.GetStoredField(f), id);

    internal static Database.Error Check(SObject r, bool inserting)
    {
        if (TooLong(r) is { } tooLong) return tooLong;
        switch (r.ApiName)
        {
            case "Account" or "Lead":
                if (GeneratedFieldAccess.Number(r.GetStoredField("NumberOfEmployees")) is { } n && global::System.Math.Abs(n) > 99999999m)
                    return Err(StatusCode.NUMBER_OUTSIDE_VALID_RANGE, "Employees: value outside of valid range on numeric field: " + n, "NumberOfEmployees");
                if (r.ApiName == "Account" && !inserting && r.Id != null)
                {
                    var up = DataCompatRuntime.AsId(r.GetStoredField("ParentId"));
                    for (var hops = 0; up != null && hops < 100; hops++)
                    {
                        if (up.to15() == r.Id.to15()) return Err(StatusCode.CIRCULAR_DEPENDENCY, "A parent account can't be the child of an account it's already a parent of.", "ParentId");
                        up = DataCompatRuntime.AsId(CorpusApiRuntime.Stored(up)?.GetStoredField("ParentId"));
                    }
                }
                break;
            case "Opportunity":
                if (GeneratedFieldAccess.Number(r.GetStoredField("Probability")) is < 0m or > 100m)
                    return Err(StatusCode.FIELD_INTEGRITY_EXCEPTION, "Probability must be between 0 and 100", "Probability");
                break;
            case "PricebookEntry" when inserting:
                if (CorpusApiRuntime.All("PricebookEntry").Any(o => Same(r, o, "Pricebook2Id") && Same(r, o, "Product2Id") && Str(r, "CurrencyIsoCode") == Str(o, "CurrencyIsoCode")))
                    return Err(StatusCode.DUPLICATE_VALUE, "This price definition already exists in this price book");
                break;
            case "CampaignMember" when inserting:
                var who = r.GetStoredField("ContactId") != null ? "ContactId" : "LeadId";
                if (CorpusApiRuntime.All("CampaignMember").Any(o => Same(r, o, "CampaignId") && Same(r, o, who)))
                    return Err(StatusCode.DUPLICATE_VALUE, "Already a campaign member.");
                break;
        }
        return null;
    }

    private static string DeveloperName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var s = global::System.Text.RegularExpressions.Regex.Replace(name.Trim(), "[^A-Za-z0-9]+", "_").Trim('_');
        if (s.Length == 0) return null;
        return char.IsDigit(s[0]) ? "X" + s : s;
    }

    private static ID Side(string type, params (string Field, object Value)[] values)
    {
        var record = SchemaCatalog.NewSObject(type);
        foreach (var (f, v) in values) if (v != null) record.put(f, v);
        var id = LocalDatabase.InsertHandler(new List<SObject> { record }, true)[0].getId();
        if (CorpusApiRuntime.Stored(id) is { } stored) { Defaults(stored); Derive(stored, record, true); }
        return id;
    }

    private static void SideEffects(SObject record, SObject r, bool updating)
    {
        switch (r.ApiName)
        {
            case "Opportunity":
                if (updating && record.isSet("Amount") && GeneratedFieldAccess.Flag(r.GetStoredField("HasOpportunityLineItem")) == true) Refresh(new HashSet<ID> { r.Id });
                break;
            case "Case":
                if (!updating) Fill(r, "IsClosedOnCreate", GeneratedFieldAccess.Flag(r.GetStoredField("IsClosed")) == true);
                break;
            case "PricebookEntry":
                var product = Ref(r, "Product2Id");
                Copy(product, r, "Name");
                Copy(product, r, "ProductCode");
                if (!updating) Flags(r, "UseStandardPrice", "IsArchived", "IsActive");
                break;
            case "OpportunityContactRole":
                if (GeneratedFieldAccess.Flag(r.GetStoredField("IsPrimary")) != true || Ref(r, "OpportunityId") is not { } opp) break;
                foreach (var o in CorpusApiRuntime.All("OpportunityContactRole"))
                    if (Same(r, o, "OpportunityId") && !Is(o.Id, r.Id) && GeneratedFieldAccess.Flag(o.GetStoredField("IsPrimary")) == true) o.PutInternal("IsPrimary", false);
                Put(opp, "ContactId", r.GetStoredField("ContactId"));
                break;
            case "CaseComment": if (!updating) Flags(r, "IsPublished"); break;
            case "Order": if (!updating) Flags(r, "IsReductionOrder"); break;
            case "ContentDocumentLink":
                if (!updating) { Fill(r, "ShareType", "V"); Fill(r, "Visibility", "AllUsers"); }
                break;
            case "Group":
                if (updating) break;
                Fill(r, "DeveloperName", DeveloperName(Str(r, "Name")));
                Fill(r, "Type", "Regular");
                Fill(r, "DoesIncludeBosses", true);
                Flags(r, "DoesSendEmailToMembers");
                break;
            case "UserRole":
                if (updating) break;
                Fill(r, "DeveloperName", DeveloperName(Str(r, "Name")));
                Fill(r, "OpportunityAccessForAccountOwner", "Edit");
                Fill(r, "CaseAccessForAccountOwner", "Edit");
                Fill(r, "ContactAccessForAccountOwner", "Edit");
                break;
            case "PermissionSet":
                if (updating) break;
                Flags(r, "HasActivationRequired");
                break;
            case "EmailMessage":
                if (updating) break;
                Fill(r, "Status", r.GetStoredField("ParentId") != null ? "3" : "5");
                Flags(r, "Incoming", "HasAttachment");
                Fill(r, "MessageDate", Datetime.now());
                Fill(r, "RelatedToId", r.GetStoredField("ParentId"));
                if (r.GetStoredField("ParentId") is { } parent && r.GetStoredField("ActivityId") == null && Str(r, "Status") != "5" && FormulaRuntime.FlowField(r.ApiName, "ActivityId") != null)
                {
                    var task = Side("Task", ("WhatId", parent), ("Subject", "Email: " + Str(r, "Subject")), ("Status", "Completed"), ("TaskSubtype", "Email"), ("ActivityDate", Date.today()));
                    if (CorpusApiRuntime.Stored(task) is { } t) { t.PutInternal("IsClosed", true); Fill(t, "CompletedDateTime", Datetime.now()); Copy(Ref(r, "ParentId"), t, "AccountId"); }
                    Put(r, "ActivityId", task);
                }
                break;
        }
    }

    internal static Date ConversionClose()
    {
        var today = Date.today();
        var last = (today.month() - 1) / 3 * 3 + 3;
        return Date.newInstance(today.year(), last, Date.daysInMonth(today.year(), last));
    }

    internal static Database.Error BadConversion(string status)
    {
        if (string.IsNullOrWhiteSpace(status)) return null;
        StatusRows.Prepare("SELECT Id FROM LeadStatus");
        var row = CorpusApiRuntime.All("LeadStatus").FirstOrDefault(s => string.Equals(Str(s, "ApiName"), status, StringComparison.OrdinalIgnoreCase));
        return row != null && GeneratedFieldAccess.Flag(row.GetStoredField("IsConverted")) == false ? Err(StatusCode.INVALID_STATUS, "invalid convertedStatus: " + status) : null;
    }

    internal static void AfterConversion(SObject lead, ID account, ID contact, ID opportunity, bool created)
    {
        if (lead?.Id == null || contact == null) return;
        if (created && opportunity != null && !CorpusApiRuntime.All("OpportunityContactRole").Any(o => Is(o.GetStoredField("OpportunityId"), opportunity) && Is(o.GetStoredField("ContactId"), contact)))
        {
            Side("OpportunityContactRole", ("OpportunityId", opportunity), ("ContactId", contact), ("IsPrimary", true));
            if (CorpusApiRuntime.Stored(opportunity) is { } opp) Put(opp, "ContactId", contact);
        }
        foreach (var type in new[] { "Task", "Event" })
            foreach (var a in CorpusApiRuntime.All(type))
                if (Is(a.GetStoredField("WhoId"), lead.Id)) { a.PutInternal("WhoId", contact); Fill(a, "AccountId", account); }
        if (created && opportunity != null) ConvertedCampaign(lead, opportunity);
        HashSet<ID> campaigns = null;
        foreach (var m in CorpusApiRuntime.All("CampaignMember"))
        {
            if (!Is(m.GetStoredField("LeadId"), lead.Id)) continue;
            m.PutInternal("ContactId", contact);
            Member(m);
            if (DataCompatRuntime.AsId(m.GetStoredField("CampaignId")) is { } c) (campaigns ??= new()).Add(c);
        }
        Refresh(campaigns);
    }
}

internal static partial class StandardRecordDefaults
{
    // LastActivityDate is the latest due date of a closed task or past event on the record.
    internal static void TouchActivity(SObject a)
    {
        if (a?.ApiName is not ("Task" or "Event") || GeneratedFieldAccess.Day(a.GetStoredField("ActivityDate")) is not { } day) return;
        if (a.ApiName == "Task" ? GeneratedFieldAccess.Flag(a.GetStoredField("IsClosed")) != true : day > Date.today()) return;
        foreach (var f in new[] { "WhoId", "WhatId", "AccountId" })
            if (Ref(a, f) is { } target && (GeneratedFieldAccess.Day(target.GetStoredField("LastActivityDate")) is not { } old || day > old)) Put(target, "LastActivityDate", day);
    }
}
