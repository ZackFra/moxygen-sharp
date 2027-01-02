using System.Globalization;

namespace Apex.System;

public static partial class SchemaCatalog
{
    // Standard fields that newer orgs describe and fill on insert.
    private static void AddWide21BFields()
    {
        ExtendGenerated("Contact", Field("Contact", "IsPriorityRecord", DisplayType.BOOLEAN));
        ExtendGenerated("Lead", Field("Lead", "IsPriorityRecord", DisplayType.BOOLEAN), Field("Lead", "LastTransferDate", DisplayType.DATETIME));
        ExtendGenerated("Asset", Field("Asset", "HasLifecycleManagement", DisplayType.BOOLEAN));
    }
}

public static partial class SoqlCompat
{
    private static int Rank(Dictionary<string, int> ranks, string n) =>
        n.EndsWith("Address") && ranks.TryGetValue(n[..^7] + "Street", out var r) ? r : int.MaxValue;

    // The catalog gives some objects an owner column that the org does not have.
    private static bool Ownerless(string target, string name) =>
        name == "OwnerId" && !target.Contains("__") && OrgACompat.DescribeOrder(target) is { } ranks && !ranks.ContainsKey(name);
}

// Required fields, wording and insert defaults of standard records, observed on a live org.
internal static partial class StandardRecordDefaults
{
    private static readonly HashSet<string> Needs = new()
    {
        "CaseComment", "PricebookEntry", "Idea", "IdeaComment", "Entitlement", "EmailTemplate", "TopicAssignment", "EntitySubscription",
        "FeedItem", "FeedComment", "Holiday", "CaseTeamMember", "Group", "Contract", "Order",
    };

    private static readonly HashSet<string> Viewed = new() { "Account", "Contact", "Lead", "Opportunity", "Case", "Campaign", "Pricebook2", "Contract" };

    private static readonly HashSet<string> SystemGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        "Role", "RoleAndSubordinates", "RoleAndSubordinatesInternal", "Organization", "Manager", "ManagerAndSubordinatesInternal",
        "PRMOrganization", "AllCustomerPortal", "Territory", "TerritoryAndSubordinates", "GuestUserGroup", "CollaborationGroup",
    };

    private static readonly string[] CampaignCosts = { "ActualCost", "BudgetedCost", "ExpectedRevenue" };

    internal static bool CheckedNeeds(SObject r) => lenient == 0 && CorpusApiRuntime.IsDeletedHandler != null && r?.ApiName is { } t && Needs.Contains(t);

    private static Database.Error CrossRef() => Err(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
    private static Database.Error MissingOne(string f) => Err(StatusCode.REQUIRED_FIELD_MISSING, "missing required field: [" + f + "]", f);

    private static bool Absent(SObject r, string f) => Lacks(r, f) && FormulaRuntime.FlowField(r.ApiName, f) != null;

    private static Database.Error MissingAll(SObject r, params string[] names)
    {
        var absent = names.Where(n => Absent(r, n)).ToArray();
        if (absent.Length == 0) return null;
        var e = Err(StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [" + string.Join(", ", absent) + "]");
        foreach (var n in absent) e.AddField(n);
        return e;
    }

    internal static Database.Error CheckNeeds(SObject r, bool inserting)
    {
        if (!CheckedNeeds(r)) return null;
        if (r.ApiName is "Contract" or "Order") return CheckStatus(r, inserting);
        if (!inserting || r.Id != null) return null;
        switch (r.ApiName)
        {
            case "CaseComment": return Absent(r, "ParentId") ? MissingOne("ParentId") : null;
            case "IdeaComment": return Absent(r, "IdeaId") ? MissingOne("IdeaId") : null;
            case "Idea": return Absent(r, "CommunityId") ? Missing("CommunityId") : null;
            case "PricebookEntry":
                return Absent(r, "UnitPrice") && !On(r, "UseStandardPrice") ? Err(StatusCode.REQUIRED_FIELD_MISSING, "UnitPrice field is required", "UnitPrice") : null;
            case "Entitlement": return Absent(r, "Name") ? Err(Bad, "You must enter a name for your entitlement.", "Name") : null;
            case "EmailTemplate":
                if (Absent(r, "DeveloperName")) return Err(Bad, "Template Unique Name must be provided.", "DeveloperName");
                return Absent(r, "FolderId") ? CrossRef() : null;
            case "TopicAssignment":
                if (Absent(r, "EntityId")) return Err(StatusCode.INVALID_FIELD, "Failed to assign topic to null. Please ensure you have permissions to assign topics for this record.", "EntityId");
                return Absent(r, "TopicId") ? Missing("TopicId") : null;
            case "EntitySubscription":
                if (Absent(r, "SubscriberId")) return CrossRef();
                return Absent(r, "ParentId") ? Missing("ParentId") : null;
            case "FeedItem":
                if (Absent(r, "Body") && (Empty(r.GetStoredField("Type")) || SoqlCompat.Same(Str(r, "Type"), "TextPost"))
                    && Empty(r.GetStoredField("LinkUrl")) && Empty(r.GetStoredField("RelatedRecordId")) && Empty(r.GetStoredField("ContentData"))) return Missing("Body");
                return Absent(r, "ParentId") ? Missing("ParentId") : null;
            case "FeedComment":
                if (Absent(r, "CommentBody") && (Empty(r.GetStoredField("CommentType")) || SoqlCompat.Same(Str(r, "CommentType"), "TextComment"))
                    && Empty(r.GetStoredField("RelatedRecordId"))) return Missing("CommentBody");
                return Absent(r, "FeedItemId") ? Missing("FeedItemId") : null;
            case "Holiday":
                if (Absent(r, "ActivityDate") && !On(r, "IsRecurrence") && Empty(r.GetStoredField("RecurrenceStartDate"))) return Missing("ActivityDate");
                return Absent(r, "Name") ? Missing("Name") : null;
            case "CaseTeamMember":
                if (Absent(r, "ParentId")) return Err("UNKNOWN_EXCEPTION", "invalid parameter value");
                return MissingAll(r, "MemberId", "TeamRoleId");
            case "Group":
                return Str(r, "Type") is { } type && SystemGroups.Contains(type) ? Err(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, "insufficient access rights on cross-reference id") : null;
        }
        return null;
    }

    // Contract and order statuses are restricted picklists.
    private static Database.Error CheckStatus(SObject r, bool inserting)
    {
        if (Str(r, "Status") is not { Length: > 0 } status || FormulaRuntime.FlowField(r.ApiName, "Status") is not { } field) return null;
        if (inserting ? r.Id != null : r.Id == null || CorpusApiRuntime.Stored(r.Id) is not { } prior || string.Equals(Str(prior, "Status"), status)) return null;
        if (inserting && new[] { "AccountId", "EffectiveDate" }.Any(f => (r.ApiName == "Order" || f == "AccountId") && Lacks(r, f))) return null;
        var values = field.getPicklistValues()?.Select(v => v.getValue()).ToArray() ?? Array.Empty<string>();
        if (values.Length == 0) values = OrgACompat.Find(r.ApiName, "Status")?.Values ?? Array.Empty<string>();
        if (values.Length == 0 || values.Any(v => SoqlCompat.Same(v, status.Trim()))) return null;
        return Err(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, "Status: bad value for restricted picklist field: " + status, "Status");
    }

    // A new campaign shows only the hierarchy costs it was given. Updates and hierarchy changes fill the rest with zero.
    private static bool InHierarchy(SObject c, string f) => !CampaignCosts.Contains(f) || c.GetStoredField(f) != null || c.GetStoredField("Hierarchy" + f) != null;

    private static void FillHierarchy(SObject c) { foreach (var f in CampaignCosts) Fill(c, "Hierarchy" + f, Num(c, f)); }

    // The platform prints dates before October 1582 in the Julian calendar.
    internal static string Weekday(global::System.DateTime t)
    {
        int y = t.Year, m = t.Month, d = t.Day;
        if (t >= new global::System.DateTime(1582, 10, 15)) return t.ToString("ddd", CultureInfo.InvariantCulture);
        var a = (14 - m) / 12;
        var yy = y + 4800 - a;
        var mm = m + 12 * a - 3;
        var jdn = d + (153 * mm + 2) / 5 + 365 * yy + yy / 4 - 32083;
        return CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedDayNames[(jdn + 1) % 7];
    }

    internal static void AfterNeedsSave(SObject r, bool updating)
    {
        if (r?.ApiName == null) return;
        if (r.ApiName == "Campaign")
        {
            if (updating) FillHierarchy(r);
            if (Ref(r, "ParentId") is { } up)
            {
                FillHierarchy(r);
                for (var hops = 0; up != null && hops < 10; hops++, up = Ref(up, "ParentId")) FillHierarchy(up);
            }
        }
        if (updating) return;
        var created = r.GetStoredField("CreatedDate");
        if (Viewed.Contains(r.ApiName)) { Fill(r, "LastViewedDate", created); Fill(r, "LastReferencedDate", created); }
        switch (r.ApiName)
        {
            case "Contact": Flags(r, "IsPriorityRecord"); break;
            case "Lead": Flags(r, "IsPriorityRecord"); Fill(r, "LastTransferDate", created); break;
            case "Asset": Flags(r, "HasLifecycleManagement"); break;
            case "Document": Fill(r, "Body", new Blob(Array.Empty<byte>())); break;
            case "Case":
                Fill(r, "MilestoneStatus", "");
                if (r.GetStoredField("BusinessHoursId") == null && FormulaRuntime.FlowField("Case", "BusinessHoursId") != null)
                {
                    SoqlCompat.Seed?.Invoke("BusinessHours");
                    Fill(r, "BusinessHoursId", CorpusApiRuntime.All("BusinessHours").FirstOrDefault(h => On(h, "IsDefault"))?.Id);
                }
                break;
        }
    }
}
