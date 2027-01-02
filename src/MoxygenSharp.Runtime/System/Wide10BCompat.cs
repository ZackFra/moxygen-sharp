namespace Apex.System;

// Defaults, derived fields and integrity rules of further standard objects, observed on a live org.
internal static partial class StandardRecordDefaults
{
    private static readonly Dictionary<string, string[]> OffFlags = new()
    {
        ["Individual"] = "HasOptedOutGeoTracking HasOptedOutProcessing HasOptedOutProfiling HasOptedOutSolicit HasOptedOutTracking CanStorePiiElsewhere ShouldForget SendIndividualData IsHomeOwner".Split(' '),
        ["Entitlement"] = new[] { "IsPerIncident" },
        ["WorkOrder"] = new[] { "IsStopped" },
        ["Solution"] = new[] { "IsPublished", "IsPublishedInPublicKb", "IsReviewed" },
        ["AccountContactRole"] = new[] { "IsPrimary" },
        ["Partner"] = new[] { "IsPrimary" },
        ["FeedItem"] = "IsRichText HasFeedEntity HasVerifiedComment IsClosed".Split(' '),
        ["FeedComment"] = new[] { "IsRichText", "IsVerified" },
        ["EmailMessage"] = "IsTracked IsOpened IsBounced IsExternallyVisible IsClientManaged".Split(' '),
        ["Contact"] = new[] { "IsEmailBounced" },
        ["Event"] = new[] { "IsRecurrence2" },
        ["ContentDistribution"] = "PreferencesExpires PreferencesNotifyRndtnComplete PreferencesPasswordRequired".Split(' '),
        ["Document"] = "IsPublic IsInternalUseOnly IsBodySearchable".Split(' '),
        ["CampaignMemberStatus"] = new[] { "IsDefault", "HasResponded" },
        ["ContactPointEmail"] = new[] { "IsPrimary" },
        ["ContactPointPhone"] = "IsPrimary IsSmsCapable IsFaxCapable IsBusinessPhone IsPersonalPhone".Split(' '),
        ["Macro"] = new[] { "IsAlohaSupported", "IsLightningSupported" },
    };

    private static readonly string[] CampaignTotals = "NumberOfLeads NumberOfContacts NumberOfResponses NumberOfConvertedLeads NumberOfOpportunities NumberOfWonOpportunities AmountAllOpportunities AmountWonOpportunities NumberSent".Split(' ');
    private static readonly string[] CampaignHierarchy = CampaignTotals.Concat(new[] { "ActualCost", "BudgetedCost", "ExpectedRevenue" }).ToArray();

    private static bool On(SObject r, string f) => GeneratedFieldAccess.Flag(r.GetStoredField(f)) == true;
    private static Date DayOf(SObject r, string f) => GeneratedFieldAccess.Day(r.GetStoredField(f));

    internal static void AfterMoreSave(SObject r, bool updating)
    {
        if (r?.ApiName == null) return;
        if (!updating && OffFlags.TryGetValue(r.ApiName, out var off)) Flags(r, off);
        switch (r.ApiName)
        {
            case "Entitlement":
                if (!updating) PickObserved(r, "Type", "Phone Support");
                Put(r, "Status", TermStatus(r));
                break;
            case "ServiceContract":
                if (!updating)
                {
                    PickObserved(r, "ApprovalStatus", "Draft");
                    foreach (var f in new[] { "Subtotal", "TotalPrice", "Discount" }) Fill(r, f, 0.00m);
                    Fill(r, "LineItemCount", 0);
                }
                Put(r, "Status", TermStatus(r));
                Put(r, "GrandTotal", Num(r, "TotalPrice") + Num(r, "Tax") + Num(r, "ShippingHandling") + 0.00m);
                break;
            case "WorkOrder":
                WorkStatus(r, updating);
                if (!updating) Fill(r, "Discount", 0.00m);
                WorkTotals(r);
                break;
            case "WorkOrderLineItem":
                WorkStatus(r, updating);
                if (!updating) Fill(r, "LineItemNumber", (CorpusApiRuntime.All("WorkOrderLineItem").Where(l => Same(r, l, "WorkOrderId")).Select(l => int.TryParse(Str(l, "LineItemNumber"), out var k) ? k : 0).DefaultIfEmpty(0).Max() + 1).ToString("00000000"));
                if (Ref(r, "WorkOrderId") is { } order) WorkTotals(order);
                break;
            case "Topic" when !updating: Fill(r, "TalkingAbout", 1); break;
            case "Solution" when !updating: PickObserved(r, "Status", "Draft"); Fill(r, "TimesUsed", 0); break;
            case "FeedItem" when !updating:
                Fill(r, "CommentCount", 0); Fill(r, "LikeCount", 0);
                Fill(r, "HasLink", r.GetStoredField("LinkUrl") != null);
                Fill(r, "Status", "Published");
                break;
            case "FeedComment":
                if (!updating) { Fill(r, "CommentType", "TextComment"); Fill(r, "Status", "Published"); }
                if (Ref(r, "FeedItemId") is { } feed) CountComments(feed);
                break;
            case "EmailMessage" when !updating:
                if (r.GetStoredField("TextBody") == null && Str(r, "HtmlBody") is { Length: > 0 } html && Wide10BCompat.Plain(html, true) is { Length: > 0 } plain) Put(r, "TextBody", plain);
                break;
            case "ContentDistribution" when !updating:
                foreach (var f in new[] { "PreferencesAllowOriginalDownload", "PreferencesAllowPDFDownload", "PreferencesAllowViewInBrowser", "PreferencesLinkLatestVersion", "PreferencesNotifyOnVisit" }) Fill(r, f, true);
                break;
            case "Document" when !updating:
                Fill(r, "DeveloperName", "DOC" + r.Id?.to15());
                break;
            case "ContactPointEmail": Put(r, "Name", r.GetStoredField("EmailAddress")); break;
            case "ContactPointPhone": Put(r, "Name", r.GetStoredField("TelephoneNumber")); break;
            case "CampaignMemberStatus" when !updating:
                if (r.GetStoredField("SortOrder") == null)
                    Fill(r, "SortOrder", CorpusApiRuntime.All("CampaignMemberStatus").Where(s => Same(r, s, "CampaignId")).Select(s => GeneratedFieldAccess.Int(s.GetStoredField("SortOrder")) ?? 2).DefaultIfEmpty(2).Max() + 1);
                break;
            case "Asset":
                var level = 1;
                for (var up = Ref(r, "ParentId"); up != null && level < 100; up = Ref(up, "ParentId")) level++;
                Put(r, "AssetLevel", level);
                break;
            case "Contract":
                if (Str(r, "StatusCode") == "Activated") { Fill(r, "ActivatedDate", Datetime.now()); Fill(r, "ActivatedById", UserInfo.getUserId()); }
                break;
            case "Case" when updating:
                if (On(r, "IsClosedOnCreate") && !On(r, "IsClosed")) Put(r, "IsClosedOnCreate", false);
                break;
            case "Campaign" when !updating:
                foreach (var f in CampaignTotals) Fill(r, f, 0);
                foreach (var f in CampaignHierarchy) if (InHierarchy(r, f)) Fill(r, "Hierarchy" + f, Num(r, f));
                break;
        }
    }

    // Some catalog picklists are localized, so the observed default applies unless the project declares its own.
    private static void PickObserved(SObject r, string f, string fallback)
    {
        Pick(r, f, fallback);
        if (r.GetStoredField(f) == null && FormulaRuntime.FlowField(r.ApiName, f) is { } field && !StandardValueSets.TryDeclaredDefault(field.Definition, out _)) Put(r, f, fallback);
    }

    private static void StageMoved(SObject r)
    {
        if (Stages.TryGetValue(r.Id.to15(), out var before) && !string.Equals(before, Str(r, "StageName"), StringComparison.OrdinalIgnoreCase)) Put(r, "LastStageChangeDate", Datetime.now());
    }

    private static string TermStatus(SObject r)
    {
        var today = Date.today();
        if (DayOf(r, "EndDate") is { } end && end < today) return "Expired";
        return DayOf(r, "StartDate") is { } start && start <= today ? "Active" : "Inactive";
    }

    private static void WorkStatus(SObject r, bool updating)
    {
        if (!updating) { PickObserved(r, "Status", "New"); PickObserved(r, "Priority", "Low"); }
        var category = (Str(r, "Status") ?? "").Replace(" ", "").ToLowerInvariant() switch
        {
            "new" => "New", "inprogress" => "InProgress", "onhold" => "OnHold", "completed" => "Completed",
            "closed" => "Closed", "cannotcomplete" => "CannotComplete", "canceled" => "Canceled", _ => null,
        };
        if (category != null) Put(r, "StatusCategory", category);
        Put(r, "IsClosed", category == "Closed");
    }

    private static void WorkTotals(SObject r)
    {
        var lines = CorpusApiRuntime.All("WorkOrderLineItem").Where(l => Is(l.GetStoredField("WorkOrderId"), r.Id)).ToArray();
        var subtotal = lines.Sum(l => Num(l, "Subtotal"));
        var total = lines.Sum(l => Num(l, "TotalPrice"));
        if (lines.Length == 0) { subtotal = Num(r, "Subtotal"); total = Num(r, "TotalPrice"); }
        if (Num(r, "Subtotal") == 0m) Put(r, "Subtotal", 0.00m);
        if (Num(r, "TotalPrice") == 0m) Put(r, "TotalPrice", 0.00m);
        Put(r, "GrandTotal", total + Num(r, "Tax") + 0.00m);
        Put(r, "Discount", subtotal == 0m ? 0.00m : global::System.Math.Round((subtotal - total) / subtotal * 100m, 2) + 0.00m);
    }

    private static void CountComments(SObject feed) =>
        Put(feed, "CommentCount", CorpusApiRuntime.All("FeedComment").Count(c => Is(c.GetStoredField("FeedItemId"), feed.Id)));

    // ---------- Values computed when queried ----------

    internal static bool IsOpenActivity(SObject a)
    {
        if (a.ApiName == "Task") return !On(a, "IsClosed");
        if (On(a, "IsAllDayEvent")) return (DayOf(a, "EndDate") ?? DayOf(a, "ActivityDate")) is { } day && day >= Date.today();
        return GeneratedFieldAccess.Stamp(a.GetStoredField("EndDateTime") ?? a.GetStoredField("ActivityDateTime")) is { } end && end.getTime() >= Datetime.now().getTime();
    }

    private static bool Mentions(string soql, string word) => soql.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;

    internal static void PrepareDerived(string soql)
    {
        if (Mentions(soql, "HasOpenActivity") || Mentions(soql, "HasOverdueTask"))
        {
            var open = new HashSet<string>();
            var late = new HashSet<string>();
            var today = Date.today();
            foreach (var type in new[] { "Task", "Event" })
                foreach (var a in CorpusApiRuntime.All(type))
                {
                    if (DataCompatRuntime.AsId(a.GetStoredField("WhatId"))?.to15() is not { } what || !what.StartsWith("006") || !IsOpenActivity(a)) continue;
                    open.Add(what);
                    if (type == "Task" && DayOf(a, "ActivityDate") is { } due && due < today) late.Add(what);
                }
            foreach (var o in CorpusApiRuntime.All("Opportunity"))
            {
                Put(o, "HasOpenActivity", open.Contains(o.Id.to15()));
                Put(o, "HasOverdueTask", late.Contains(o.Id.to15()));
            }
        }
        PrepareViews(soql);
        if (Mentions(soql, "CommentCount")) foreach (var feed in CorpusApiRuntime.All("FeedItem")) CountComments(feed);
        if (Mentions(soql, "Campaign") && (Mentions(soql, "Opportunit") || Mentions(soql, "Hierarchy") || Mentions(soql, "NumberOfConvertedLeads") || Mentions(soql, "FIELDS("))) CampaignStats();
    }

    private static void CampaignStats()
    {
        var campaigns = CorpusApiRuntime.All("Campaign").ToDictionary(c => c.Id.to15());
        if (campaigns.Count == 0) return;
        var deals = CorpusApiRuntime.All("Opportunity").Where(o => o.GetStoredField("CampaignId") != null).ToLookup(o => DataCompatRuntime.AsId(o.GetStoredField("CampaignId")).to15());
        var converted = CorpusApiRuntime.All("CampaignMember").Where(m => m.GetStoredField("CampaignId") != null && Ref(m, "LeadId") is { } l && On(l, "IsConverted")).ToLookup(m => DataCompatRuntime.AsId(m.GetStoredField("CampaignId")).to15());
        var sums = new Dictionary<string, Dictionary<string, decimal>>();
        foreach (var (key, c) in campaigns)
        {
            var mine = deals[key].ToArray();
            var won = mine.Where(o => On(o, "IsWon")).ToArray();
            Put(c, "NumberOfOpportunities", mine.Length);
            Put(c, "NumberOfWonOpportunities", won.Length);
            Put(c, "AmountAllOpportunities", mine.Sum(o => Num(o, "Amount")));
            Put(c, "AmountWonOpportunities", won.Sum(o => Num(o, "Amount")));
            Put(c, "NumberOfConvertedLeads", converted[key].Count());
            var at = c;
            for (var hops = 0; at != null && hops < 10; hops++)
            {
                var k = at.Id.to15();
                if (!sums.TryGetValue(k, out var sum)) sums[k] = sum = new();
                foreach (var f in CampaignHierarchy) if (InHierarchy(c, f)) sum[f] = sum.GetValueOrDefault(f) + Num(c, f);
                at = DataCompatRuntime.AsId(at.GetStoredField("ParentId")) is { } up ? campaigns.GetValueOrDefault(up.to15()) : null;
            }
        }
        foreach (var (key, c) in campaigns)
            foreach (var f in CampaignHierarchy) Put(c, "Hierarchy" + f, sums[key].TryGetValue(f, out var total) ? total : null);
    }

    // A converted lead's new opportunity belongs to the lead's latest campaign.
    private static void ConvertedCampaign(SObject lead, ID opportunity)
    {
        var member = CorpusApiRuntime.All("CampaignMember").LastOrDefault(m => Is(m.GetStoredField("LeadId"), lead.Id));
        if (member != null && CorpusApiRuntime.Stored(opportunity) is { } o) Fill(o, "CampaignId", member.GetStoredField("CampaignId"));
    }

    // ---------- Integrity ----------

    internal static bool CheckedMore(SObject r) => lenient == 0 && CorpusApiRuntime.IsDeletedHandler != null &&
        r?.ApiName is "Campaign" or "Order" or "Contract" or "Entitlement" or "Topic" or "GroupMember" or "Partner" or "Task" or "Event" or "CampaignMember" or "Account" or "Case";

    internal static Database.Error CheckMore(SObject r, bool inserting)
    {
        if (!CheckedMore(r)) return null;
        SObject prior = null;
        if (inserting) { if (r.Id != null) return null; }
        else if (r.Id == null || (prior = CorpusApiRuntime.Stored(r.Id)) == null) return null;
        object V(string f) => prior != null && !r.isSet(f) ? prior.GetStoredField(f) : r.GetStoredField(f);
        bool Touched(params string[] f) => prior == null || f.Any(r.isSet);
        bool Backwards(string a, string b) => Touched(a, b) && GeneratedFieldAccess.Day(V(a)) is { } s && GeneratedFieldAccess.Day(V(b)) is { } e && e < s;
        Database.Error Long(string f, int max, string label)
        {
            if (r.GetStoredField(f) is not string text || text.Length <= max || text.Trim().Length <= max) return null;
            if (r.getOptions()?.AllowFieldTruncation == true) { r.put(f, text.Trim().Substring(0, max)); return null; }
            return Err(StatusCode.STRING_TOO_LONG, label + ": data value too large: " + text + " (max length=" + max + ")", f);
        }
        ID Id(string f) { try { return DataCompatRuntime.AsId(V(f)); } catch (global::System.Exception) { return null; } }
        const string bad = StatusCode.FIELD_INTEGRITY_EXCEPTION;
        switch (r.ApiName)
        {
            case "Account": return Long("Phone", 40, "Account Phone");
            case "Case": return Long("Subject", 255, "Subject");
            case "Campaign": return Backwards("StartDate", "EndDate") ? Err(bad, "The campaign end date should not be before the start date.", "StartDate") : null;
            case "Order": return Backwards("EffectiveDate", "EndDate") ? Err(bad, "Order End Date can't be earlier than Order Start Date.", "EndDate") : null;
            case "Entitlement": return Backwards("StartDate", "EndDate") ? Err(bad, "The end date must be equal to or later than the start date.", "StartDate") : null;
            case "Contract":
                return GeneratedFieldAccess.Number(r.GetStoredField("ContractTerm")) is < 0m ? Err(bad, "Contract Term must be a positive value.", "ContractTerm") : null;
            case "Topic" when inserting:
                return Str(r, "Name") is { } name && CorpusApiRuntime.All("Topic").Any(t => string.Equals(Str(t, "Name"), name.Trim(), StringComparison.OrdinalIgnoreCase))
                    ? Err(StatusCode.DUPLICATE_VALUE, "A topic with the name, " + name.Trim() + ", already exists.", "Name") : null;
            case "GroupMember" when inserting:
                return Id("GroupId") is { } g && Id("UserOrGroupId") is { } u && g.to15() == u.to15()
                    ? Err(StatusCode.CIRCULAR_DEPENDENCY, "One of the groups below is already a parent of this group.", "UserOrGroupId") : null;
            case "Partner" when inserting:
                if (Id("AccountFromId") is { } from && Id("AccountToId") is { } to && from.to15() == to.to15())
                {
                    var e = Err(bad, "You can't relate an account to itself.", "AccountToId");
                    e.AddField("AccountFromId");
                    return e;
                }
                return null;
            case "CampaignMember" when inserting:
                return V("ContactId") == null && V("LeadId") == null && V("AccountId") == null && V("LeadOrContactId") == null && !r.GetParents().Any()
                    ? Err(StatusCode.REQUIRED_FIELD_MISSING, "Attempted to add a campaign member where either the member id 'null' or the campaign id '" + Id("CampaignId")?.to15() + "' is null.") : null;
            case "Task" or "Event":
                if (r.ApiName == "Task" && Long("Subject", 255, "Subject") is { } tooLong) return tooLong;
                if (!Touched("WhatId", "WhoId") || Id("WhatId") is not { } what) return null;
                if (what.to15().StartsWith("005")) return Err(bad, "Related To ID: id value of incorrect type: " + ID.valueOf(what.to15()), "WhatId");
                return Id("WhoId") is { } who && who.to15().StartsWith("00Q") ? Err(bad, "You can't relate a lead to an account or other object.", "WhatId") : null;
        }
        return null;
    }
}
