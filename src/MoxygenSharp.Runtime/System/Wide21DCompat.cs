namespace Apex.System;

public static partial class SecurityRuntime
{
    private static readonly Dictionary<string, string> LicenseKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Chatter Free"] = "CSN_User", ["Chatter External"] = "CSN_External_User", ["Identity"] = "PID_Identity_User",
        ["Guest User License"] = "PID_Guest_User", ["Customer Community"] = "PID_Customer_Community",
        ["Customer Community Login"] = "PID_Customer_Community_Login", ["Customer Community Plus"] = "PID_Customer_Community_Plus",
        ["Customer Community Plus Login"] = "PID_Customer_Community_Plus_Login", ["Partner Community"] = "PID_Partner_Community",
        ["Partner Community Login"] = "PID_Partner_Community_Login", ["Force.com - App Subscription"] = "FDC_SUB",
        ["Force.com - One App"] = "FDC_ONE", ["Salesforce Integration"] = "SALESFORCE_INTEGRATION_USER",
        ["Analytics Cloud Integration User"] = "INSIGHTS_INTEGRATION_USER", ["High Volume Customer Portal"] = "High_Volume_Customer_Portal_User",
        ["Authenticated Website"] = "High_Volume_Portal", ["External Apps Login"] = "PID_External_Apps_Login"
    };

    private static string DeclaredLicense(string profile) => Find("P:" + profile)?.License;

    // A profile that declares its userLicense points at a UserLicense of that name.
    private static ID DeclaredLicenseFor(string license, ID fallback)
    {
        if (string.IsNullOrWhiteSpace(license) || Same(license, "Salesforce")) return fallback;
        var names = Definitions.Values.Where(d => d.IsProfile && !string.IsNullOrWhiteSpace(d.License)).Select(d => d.License)
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        var id = ID.valueOf("100" + (100 + names.FindIndex(n => Same(n, license))).ToString("000000000000"));
        if (Stored(id) == null)
        {
            var key = LicenseKeys.TryGetValue(license, out var known) ? known : license.Replace(' ', '_');
            var row = new Apex.SObjects.UserLicense { Id = id, Name = license, LicenseDefinitionKey = key, Status = "Active", TotalLicenses = 10, UsedLicenses = 0 };
            row.put("MasterLabel", license);
            LocalDatabase.StoreHandler(row);
        }
        return id;
    }
}

internal static partial class SecurityEnforcement
{
    // Counting rows of some hidden setup objects reports the Id column as missing.
    private static global::System.Exception CountDenied(string target) =>
        Wide13ACompat.Suffix(target) == "" && !SecurityRuntime.Same(target, "LoginGeo")
            ? new QueryException($"No such column 'Id' on entity '{target}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.")
            : new SecurityException($"Access to entity '{target}' denied");
}

internal static partial class StandardRecordDefaults
{
    private const string CoreObjects = "Account Asset Campaign Case Contact Contract Document Entitlement Lead Opportunity Order Pricebook2 Product2 QuickText ServiceContract Solution WorkOrder";

    private static string Each(string verbs, string objects) =>
        string.Join(", ", verbs.Split(',').SelectMany(v => objects.Split(' ').Select(o => v + " " + o)));

    // Object permissions a user permission needs, in the order Salesforce reports them.
    private static readonly (string Name, string Label, string[] Needs)[] ObjectNeeds = new[]
    {
        ("ActivateContract", "Activate Contracts", "Edit Contract, Edit Order, Read Account, Read Contract, Read Order"),
        ("ActivateOrder", "Activate Orders", Each("Edit,Read", "Order")),
        ("ConvertLeads", "Convert Leads", Each("Create,Edit,Read", "Account Contact") + ", " + Each("Edit,Read", "Lead")),
        ("EditCaseComments", "Edit Case Comments", Each("Edit,Read", "Case")),
        ("EditPublicDocuments", "Manage Public Documents", Each("Create,Delete,Edit,Read", "Document")),
        ("ImportLeads", "Import Leads", Each("Create,Edit,Read", "Lead")),
        ("ImportPersonal", "Import Personal Contacts", Each("Create,Edit,Read", "Account Contact")),
        ("ManageLeads", "Manage Leads", Each("Create,Edit,Read", "Lead")),
        ("ManageSolutions", "Manage Published Solutions", Each("Create,Delete,Edit,Read", "Solution")),
        ("SolutionImport", "Import Solutions", Each("Create,Delete,Edit,Read", "Solution")),
        ("TransferAnyCase", "Transfer Cases", Each("Create,Read", "Case")),
        ("TransferAnyLead", "Transfer Leads", Each("Create,Read", "Lead")),
        ("ViewAllData", "View All Data", Each("Read", CoreObjects) + ", " + Each("View All", CoreObjects.Replace(" Pricebook2 Product2", ""))),
    }.Select(p => (p.Item1, p.Item2, p.Item3.Split(", ").OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray())).ToArray();

    private static string ObjectFlag(string verb) => verb switch
    {
        "View All" => "PermissionsViewAllRecords", "Modify All" => "PermissionsModifyAllRecords", _ => "Permissions" + verb
    };

    private static Database.Error CheckObjectNeeds(ID set, Func<string, bool> holds)
    {
        Dictionary<string, SObject> granted = null;
        // Modify All Data grants the object permissions itself.
        if (holds("ModifyAllData")) return null;
        foreach (var (name, label, needs) in ObjectNeeds)
        {
            if (!holds(name)) continue;
            if (granted == null)
            {
                granted = new(StringComparer.OrdinalIgnoreCase);
                if (set != null)
                    foreach (var row in CorpusApiRuntime.All("ObjectPermissions"))
                        if (DataCompatRuntime.AsId(row.GetStoredField("ParentId")) == set) granted[Convert.ToString(row.GetStoredField("SobjectType")) ?? ""] = row;
            }
            var missing = needs.Where(n =>
            {
                var cut = n.LastIndexOf(' ');
                var target = n[(cut + 1)..];
                if (!SchemaCatalog.Contains(target)) return false;
                return !granted.TryGetValue(target, out var row) || GeneratedFieldAccess.Flag(row.GetStoredField(ObjectFlag(n[..cut]))) != true;
            }).ToArray();
            if (missing.Length > 0) return Integrity($"Permission {label} depends on permission(s): {string.Join(", ", missing)}");
        }
        return null;
    }
}
