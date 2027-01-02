using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

// More integrity rules and defaults of standard records, observed on a live org.
internal static partial class StandardRecordDefaults
{
    private const string Bad = StatusCode.FIELD_INTEGRITY_EXCEPTION;
    private static readonly Regex AddressShape = new(@"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$", RegexOptions.Compiled);
    private static readonly Regex ApiNameShape = new(@"^[A-Za-z](?:[A-Za-z0-9]|_(?=[A-Za-z0-9]))*$", RegexOptions.Compiled);

    private static readonly HashSet<string> Ranged = new()
    {
        "Account", "Contact", "Lead", "Opportunity", "Case", "Task", "Event", "Campaign", "CampaignMember", "Contract", "Order", "OrderItem",
        "Asset", "OpportunityLineItem", "PricebookEntry", "Product2", "Quote", "QuoteLineItem", "EmailMessage", "Group", "UserRole",
        "PermissionSet", "Document", "Partner", "AccountPartner", "OpportunityPartner", "EmailMessageRelation",
    };

    private static readonly Dictionary<string, string[]> Needed = new()
    {
        ["AccountContactRole"] = new[] { "AccountId", "ContactId" },
        ["CaseContactRole"] = new[] { "CasesId", "ContactId" },
        ["ContractContactRole"] = new[] { "ContractId", "ContactId" },
        ["OpportunityCompetitor"] = new[] { "OpportunityId" },
        ["EntitlementContact"] = new[] { "EntitlementId", "ContactId" },
        ["AssetRelationship"] = new[] { "AssetId", "RelatedAssetId" },
        ["ContactPointEmail"] = new[] { "EmailAddress" },
        ["Individual"] = new[] { "LastName" },
        ["DandBCompany"] = new[] { "Name", "DunsNumber" },
        ["ContractLineItem"] = new[] { "ServiceContractId", "PricebookEntryId", "Quantity", "UnitPrice" },
        ["Macro"] = new[] { "Name" },
        ["QuickText"] = new[] { "Name", "Message" },
        ["Solution"] = new[] { "SolutionName" },
        ["Document"] = new[] { "FolderId", "Name" },
    };

    private static readonly Dictionary<string, (string Field, string Label, decimal Limit)> Ranges = new()
    {
        ["Account.AnnualRevenue"] = ("AnnualRevenue", "Annual Revenue", 1e18m),
        ["Lead.AnnualRevenue"] = ("AnnualRevenue", "Annual Revenue", 1e18m),
        ["Opportunity.Amount"] = ("Amount", "Amount", 1e18m),
        ["Opportunity.Probability"] = ("Probability", "Probability (%)", 1000m),
        ["Campaign.NumberSent"] = ("NumberSent", "Num Sent in Campaign", 1e18m),
        ["Asset.Price"] = ("Price", "Price", 1e18m),
        ["Asset.Quantity"] = ("Quantity", "Quantity", 1e10m),
        ["OpportunityLineItem.Quantity"] = ("Quantity", "Quantity", 1e10m),
        ["OpportunityLineItem.UnitPrice"] = ("UnitPrice", "Sales Price", 1e18m),
    };

    private static readonly HashSet<string> GroupTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "AllCustomerPortal", "ChannelProgramGroup", "CollaborationGroup", "DataAnalytics", "GuestUserGroup", "Manager", "ManagerAndSubordinatesInternal",
        "Organization", "Participant", "PRMOrganization", "Queue", "Regular", "Role", "RoleAndSubordinates", "RoleAndSubordinatesInternal",
        "SharingRecordCollGroup", "SharingRuleGroup", "Territory", "TerritoryAndSubordinates", "PardotUserGroup", "PardotUserRestrictedGroup",
    };

    internal static bool CheckedRanges(SObject r) => lenient == 0 && CorpusApiRuntime.IsDeletedHandler != null && r?.ApiName is { } t && (Ranged.Contains(t) || Needed.ContainsKey(t));

    private static Database.Error Errs(string code, string message, params string[] fields)
    {
        var e = new Database.Error { statusCode = code, message = message };
        foreach (var f in fields) e.AddField(f);
        return e;
    }

    private static bool Empty(object v) => v == null || v is string s && string.IsNullOrWhiteSpace(s);

    private static bool Named(SObject r, string field)
    {
        foreach (var (name, parent) in r.GetParents())
            if (parent != null && parent.Id == null && SoqlCompat.Same(SoqlCompat.Relationship(r.ApiName, name)?.getName(), field)) return true;
        return false;
    }

    private static bool Lacks(SObject r, string field) => Empty(r.GetStoredField(field)) && !Named(r, field);

    // Rules the org reports ahead of the usual required-field check.
    internal static Database.Error CheckFirst(SObject r, bool inserting)
    {
        if (!CheckedRanges(r)) return null;
        if (inserting ? r.Id != null : r.Id == null || CorpusApiRuntime.Stored(r.Id) == null) return null;
        switch (r.ApiName)
        {
            case "Opportunity" when Range(r, "Probability") is { } wide: return wide;
            case "OrderItem" when inserting && Lacks(r, "PricebookEntryId") && Lacks(r, "Product2Id"):
                return MissingAll(new[] { "OrderId", "PricebookEntryId", "Quantity" }.Where(f => Lacks(r, f)).ToArray());
        }
        return null;
    }

    private static Database.Error MissingAll(string[] fields) =>
        fields.Length == 0 ? null : Errs(StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [" + string.Join(", ", fields) + "]", fields);

    internal static Database.Error CheckRanges(SObject r, bool inserting)
    {
        if (!CheckedRanges(r)) return null;
        SObject prior = null;
        if (inserting) { if (r.Id != null) return null; }
        else if (r.Id == null || (prior = CorpusApiRuntime.Stored(r.Id)) == null) return null;
        object V(string f) => prior != null && !r.isSet(f) ? prior.GetStoredField(f) : r.GetStoredField(f);
        bool Fresh(string f) => !Empty(r.GetStoredField(f)) && (prior == null || !Equals(Convert.ToString(prior.GetStoredField(f)), Convert.ToString(r.GetStoredField(f))));

        if (Needed.TryGetValue(r.ApiName, out var needed))
        {
            var missing = needed.Where(f => FormulaRuntime.FlowField(r.ApiName, f) != null && (inserting || r.isSet(f)) && Lacks(r, f)).ToArray();
            if (missing.Length > 0) return MissingAll(missing);
        }

        foreach (var (key, value) in r.FlatFields)
        {
            if (value == null || key.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) continue;
            if (value is Date or Datetime)
            {
                if (BadDate(r, key, value, prior) is { } date) return date;
            }
            else if (value is decimal or double or int or long)
            {
                if (Range(r, key) is { } wide) return wide;
            }
        }

        switch (r.ApiName)
        {
            case "Contract" when inserting && Str(r, "Status") is { } s && (SoqlCompat.Same(s, "Activated") || SoqlCompat.Same(s, "In Approval Process")):
                return Err(StatusCode.FAILED_ACTIVATION, "Choose a valid contract status and save your changes. Ask your admin for details.", "Status");
            case "Order" when Fresh("Status") && SoqlCompat.Same(Str(r, "Status"), "Activated"):
                if (inserting) return Err(StatusCode.FAILED_ACTIVATION, "Choose a valid status and save your changes. For a new or cloned order, choose Draft. An Activated order's status can't be edited.", "Status");
                return CorpusApiRuntime.All("OrderItem").Any(i => Is(i.GetStoredField("OrderId"), r.Id)) ? null
                    : Err(StatusCode.FAILED_ACTIVATION, "An order must have at least one product.");
            case "Asset":
                if (inserting ? Lacks(r, "AccountId") && Lacks(r, "ContactId")
                    : (r.isSet("AccountId") || r.isSet("ContactId")) && Empty(V("AccountId")) && Empty(V("ContactId")))
                {
                    const string text = "Every asset needs an account, a contact, or both.";
                    return inserting ? Errs(Bad, text, "AccountId", "ContactId")
                        : Err(Bad, text, !Empty(prior.GetStoredField("ContactId")) ? "ContactId" : "AccountId");
                }
                return null;
            case "OpportunityLineItem":
                if (inserting && Lacks(r, "PricebookEntryId"))
                {
                    if (Lacks(r, "Product2Id")) return Errs(Bad, "field integrity exception: PricebookEntryId, unknown (versions 3.0 and higher must specify pricebook entry id, others must specify product id)", "PricebookEntryId", "unknown");
                    if (Ref(r, "OpportunityId") is { } opp && Empty(opp.GetStoredField("Pricebook2Id")))
                        return Err(StatusCode.REQUIRED_FIELD_MISSING, "Error: You can't select products until you've chosen a price book for this opportunity on the products related list.");
                }
                return inserting && GeneratedFieldAccess.Number(r.GetStoredField("Quantity")) == 0m ? Err(Bad, "field integrity exception: Quantity (quantity must be nonzero)", "Quantity") : null;
            case "Case" or "Campaign":
                if (r.ApiName == "Case" && Fresh("SuppliedEmail") && Mail(r, "SuppliedEmail", "Email Address") is { } mail) return mail;
                if (!inserting && Changed(r, prior, "ParentId") is { } up)
                {
                    var kind = r.ApiName.ToLowerInvariant();
                    for (var hops = 0; up != null && hops < 100; hops++)
                    {
                        if (up.to15() == r.Id.to15()) return Err(StatusCode.CIRCULAR_DEPENDENCY, $"This {kind} is parented by a {kind} that is also its child.", "ParentId");
                        up = DataCompatRuntime.AsId(CorpusApiRuntime.Stored(up)?.GetStoredField("ParentId"));
                    }
                }
                return null;
            case "Group":
                if (Fresh("Type") && !GroupTypes.Contains(Str(r, "Type"))) return Err(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, "Type: bad value for restricted picklist field: " + Str(r, "Type"), "Type");
                return (Fresh("Email") ? Mail(r, "Email", "Email") : null) ?? (Fresh("DeveloperName") ? ApiName(r, "DeveloperName", "Developer Name", "Group") : null);
            case "UserRole": return Fresh("DeveloperName") ? ApiName(r, "DeveloperName", "Developer Name", "User Role") : null;
            case "Document": return Fresh("DeveloperName") ? ApiName(r, "DeveloperName", "Document Unique Name", "Document") : null;
            case "PermissionSet":
                return Fresh("Name") && Empty(V("PermissionSetGroupId")) && GeneratedFieldAccess.Flag(V("IsOwnedByProfile")) != true ? ApiName(r, "Name", "API Name", "Permission Set") : null;
            case "Partner" or "AccountPartner" or "OpportunityPartner" when inserting:
                if (Lacks(r, "OpportunityId") && Lacks(r, "AccountFromId")) return Errs(Bad, "Either opportunityID or accountFromID required", "OpportunityId", "AccountFromId");
                return r.ApiName != "Partner" && Lacks(r, "AccountToId") ? Missing("AccountToId") : null;
            case "EmailMessageRelation" when inserting:
                return Lacks(r, "RelationId") && Lacks(r, "RelationAddress")
                    ? Errs(StatusCode.INVALID_OPERATION, "The Email Message Relation must include a value for Relation or RelationAddress.", "RelationId", "RelationAddress") : null;
            case "EmailMessage":
                if (Fresh("Status") && Str(r, "Status") is not ("0" or "1" or "2" or "3" or "4" or "5"))
                    return Err(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, "Status: bad value for restricted picklist field: " + Str(r, "Status"), "Status");
                if (Fresh("FromAddress") && Mail(r, "FromAddress", "From Address") is { } from) return from;
                foreach (var f in new[] { "ToAddress", "CcAddress", "BccAddress" })
                {
                    if (!Fresh(f)) continue;
                    foreach (var part in Str(r, f).Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        var open = part.LastIndexOf('<');
                        var address = open >= 0 && part.EndsWith('>') ? part[(open + 1)..^1].Trim() : part;
                        if (!AddressShape.IsMatch(address)) return Err(StatusCode.INVALID_EMAIL_ADDRESS, part + " is not a valid email address.", f);
                    }
                }
                return null;
        }
        return null;
    }

    // A custom price needs a standard price for the same product.
    internal static Database.Error CheckStandardPrice(SObject r, List<SObject> batch)
    {
        if (r?.ApiName != "PricebookEntry" || r.Id != null || !CheckedRanges(r)) return null;
        const string standard = "01s000000000001";
        bool Standard(SObject e) => DataCompatRuntime.AsId(e.GetStoredField("Pricebook2Id")) is { } b &&
            (b.to15() == standard || GeneratedFieldAccess.Flag(CorpusApiRuntime.Stored(b)?.GetStoredField("IsStandard")) == true);
        if (Ref(r, "Pricebook2Id") == null || Standard(r) || Ref(r, "Product2Id") == null) return null;
        bool Covers(SObject e) => e?.ApiName == "PricebookEntry" && Same(r, e, "Product2Id") && Standard(e);
        return batch.Any(Covers) || CorpusApiRuntime.All("PricebookEntry").Any(Covers) ? null
            : Err("STANDARD_PRICE_NOT_DEFINED", "Before creating a custom price, create a standard price.");
    }

    private static Database.Error Mail(SObject r, string f, string label) =>
        Str(r, f) is { } text && !AddressShape.IsMatch(text.Trim()) && !Wide23BDml.WasCut(text) ? Err(StatusCode.INVALID_EMAIL_ADDRESS, label + ": invalid email address: " + text, f) : null;

    private static Database.Error ApiName(SObject r, string f, string label, string kind) =>
        ApiNameShape.IsMatch(Str(r, f)) ? null : Err(Bad, $"{label}: The {kind} API Name can only contain underscores and alphanumeric characters. It must be unique, begin with a letter, not include spaces, not end with an underscore, and not contain two consecutive underscores.", f);

    private static Database.Error Range(SObject r, string key)
    {
        var raw = r.GetStoredField(key);
        if (raw is not (decimal or double or int or long) || raw is double d && (!double.IsFinite(d) || global::System.Math.Abs(d) > 1e27)) return null;
        var n = Convert.ToDecimal(raw);
        var size = global::System.Math.Abs(n);
        if (size <= 90) return null;
        string field, label;
        if (Ranges.TryGetValue(r.ApiName + "." + key, out var known))
        {
            if (size < known.Limit) return null;
            (field, label, _) = known;
        }
        else if (key.EndsWith("Latitude") || key.EndsWith("Longitude"))
        {
            var latitude = key.EndsWith("Latitude");
            if (size <= (latitude ? 90 : 180) || FormulaRuntime.FlowField(r.ApiName, key) is not { } f) return null;
            field = f.getName();
            var prefix = field[..^(latitude ? 8 : 9)];
            label = (prefix.Length > 0 ? prefix + " " : "") + (latitude ? "Latitude" : "Longitude");
        }
        else return null;
        return Err(StatusCode.NUMBER_OUTSIDE_VALID_RANGE, label + ": value outside of valid range on numeric field: " + n.ToString(CultureInfo.InvariantCulture), field);
    }

    // Stored dates run from 1700 through 4000.
    internal static string OutsideDates(object value)
    {
        Datetime at;
        if (value is Date day) { if (day.toDateTime().Year is >= 1700 and <= 4000 && day.year() is >= 1700 and <= 4000) return null; at = day.toDatetime(); }
        else if (value is Datetime stamp) { if (stamp.yearGmt() is >= 1700 and <= 4000) return null; at = stamp; }
        else return null;
        var t = at.toDateTime();
        return Weekday(t) + t.ToString(" MMM dd HH:mm:ss 'GMT' ", CultureInfo.InvariantCulture) + at.yearGmt().ToString(CultureInfo.InvariantCulture);
    }

    private static Database.Error BadDate(SObject r, string key, object value, SObject prior)
    {
        if (OutsideDates(value) is not { } shown) return null;
        var f = FormulaRuntime.FlowField(r.ApiName, key);
        if (f == null || f.getType() is not (DisplayType.DATE or DisplayType.DATETIME)) return null;
        var name = f.getName();
        if (name is "CreatedDate" or "LastModifiedDate" or "SystemModstamp" or "LastViewedDate" or "LastReferencedDate" or "LastActivityDate") return null;
        if (prior != null && Equals(Convert.ToString(prior.GetStoredField(name)), Convert.ToString(value))) return null;
        var label = f.getLabel();
        switch (r.ApiName, name)
        {
            case ("Task", "ActivityDate"): label = "Due Date Only"; break;
            case ("Task" or "Event", "ReminderDateTime"): label = "Reminder Date/Time"; break;
            case ("Event", "StartDateTime" or "ActivityDateTime"): (name, label) = ("ActivityDateTime", "Due Date Time"); break;
            case ("Contact", "Birthdate"): label = "Birthdate"; break;
            case ("Opportunity", "CloseDate"): label = "Close Date"; break;
        }
        return Err(Bad, label + ": invalid date: " + shown, name);
    }

    private static readonly Dictionary<string, Date> Closes = new();

    internal static void AfterRangeSave(SObject record, SObject r, bool updating)
    {
        switch (r.ApiName)
        {
            case "Account" or "Contact" or "Lead" when !updating:
                Fill(r, "CleanStatus", "Pending");
                if (r.Id != null) Fill(r, "PhotoUrl", "/services/images/photo/" + ID.valueOf(r.Id.to15()));
                if (r.ApiName == "Lead") Flags(r, "DoNotCall", "HasOptedOutOfFax");
                break;
            case "Opportunity":
                if (!updating) Fill(r, "PushCount", 0);
                if (r.Id != null && GeneratedFieldAccess.Day(r.GetStoredField("CloseDate")) is { } close)
                {
                    // Moving the close date into a later month counts as a push.
                    if (updating && Closes.TryGetValue(r.Id.to15(), out var old) && close.year() * 12 + close.month() > old.year() * 12 + old.month())
                        Put(r, "PushCount", (GeneratedFieldAccess.Int(r.GetStoredField("PushCount")) ?? 0) + 1);
                    Closes[r.Id.to15()] = close;
                }
                break;
            case "Campaign": if (!updating) Fill(r, "ExpectedResponse", 0.00m); break;
            case "Order": TwoPlaces(r, "TotalAmount"); break;
            case "Pricebook2": if (!updating) Flags(r, "IsArchived"); break;
            case "Solution": if (!updating) Flags(r, "IsHtml"); break;
            case "OpportunityContactRole": if (!updating) Flags(r, "IsPrimary"); break;
            case "CaseComment": if (!updating) Flags(r, "IsPublished"); break;
            case "CampaignMember":
                Copy(Ref(r, "ContactId") ?? Ref(r, "LeadId"), r, "OwnerId", "LeadOrContactOwnerId");
                Flags(r, "DoNotCall", "HasOptedOutOfFax");
                break;
            case "Document":
                if (!updating) Fill(r, "AuthorId", UserInfo.getUserId());
                Fill(r, "BodyLength", 0);
                break;
            case "EmailMessage":
                if (Str(r, "FromAddress") is { } from) Fill(r, "ValidatedFromAddress", from);
                break;
        }
    }
}

internal static partial class FieldConstraints
{
    private static Database.Error OutsideDates(DescribeFieldResult field, object value, SObject prior)
    {
        if (value is not (Date or Datetime) || field.isCalculated() || StandardRecordDefaults.OutsideDates(value) is not { } shown) return null;
        if (prior != null && Equals(Convert.ToString(prior.GetStoredField(field.getName())), Convert.ToString(value))) return null;
        return Error(StatusCode.FIELD_INTEGRITY_EXCEPTION, field.getLabel() + ": invalid date: " + shown, field.getName());
    }
}
