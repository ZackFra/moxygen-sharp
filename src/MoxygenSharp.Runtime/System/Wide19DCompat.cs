using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Apex.System;

// Modify All Data, permission dependencies and stricter field visibility, observed on a live org.
public static partial class SecurityRuntime
{
    private sealed partial class Definition
    {
        public bool DeclaredCustom;
    }

    internal sealed partial class Grant
    {
        // Modify All Data held by a user who is not a System Administrator.
        public bool ModifyAllData;
    }

    private static void ReadWide19DAccess(Definition d, XElement root) => d.DeclaredCustom = Flag(root, "custom");

    // A custom profile on an internal license that lists no user permissions grants none.
    // Profiles named like administrators are often partial exports, so they stay exempt.
    private static bool BareCustomProfile(Definition d) =>
        !d.DeclaresPermissions && d.DeclaredCustom && d.License is "Salesforce" or "Salesforce Platform" or "Force.com - App Subscription"
        && ProfileUserType(d.Name) == "Standard" && !d.Name.Contains("admin", StringComparison.OrdinalIgnoreCase);

    private static void AddWide19DAccess(Grant grant, Definition d)
    {
        if (!grant.AdminKnown && BareCustomProfile(d)) grant.AdminKnown = true;
    }

    private static void HoldModifyAllData(Grant grant)
    {
        grant.ModifyAllData = true;
        grant.ViewAllData = true;
        grant.ViewSetup = true;
        foreach (var p in new[] { "ViewRoles", "RunReports", "EditTask", "EditEvent", "CreateTopics", "AssignTopics", "CreateCustomizeFilters", "CreateCustomizeReports" })
            grant.UserPermissions.Add(p);
    }

    // Modify All Data opens every governed object but leaves Campaign and field security alone.
    private static void OpenModifyAllData(Grant grant)
    {
        foreach (var name in grant.Objects.Keys.ToList())
            if (!Same(name, "Campaign")) grant.Objects[name] |= Crud.All | Crud.ViewAll | Crud.ModifyAll;
    }

    private static Crud? Wide19DAccess(Grant grant, string name)
    {
        if (!grant.ModifyAllData || Same(name, "Campaign")) return null;
        if (Governed(name) || ExtraPermissioned.ContainsKey(name)) return Crud.All | Crud.ViewAll | Crud.ModifyAll;
        return null;
    }

    // The grant that governs object and field checks. Record sharing keeps treating Modify All Data as unrestricted.
    internal static Grant Effective()
    {
        if (current == null || suspended > 0) return null;
        var grant = Compute();
        return grant.Full && !(grant.ModifyAllData && grant.AdminKnown) ? null : grant;
    }

    internal static Grant EffectiveFor(ID user)
    {
        var previous = current;
        var depth = suspended;
        suspended = 0;
        current = user == DefaultUserId ? null : Stored(user);
        try { return Effective(); }
        finally { current = previous; suspended = depth; }
    }

    private static bool Strict(Grant g) => g.Minimum && !g.Standard;

    // Lookups to an object the user cannot read are hidden, and activity lookups need their own grant.
    private static bool? Wide19DField(Grant g, string target, DescribeFieldResult field)
    {
        if (!g.Minimum || g.Standard || field.getType() != DisplayType.REFERENCE) return null;
        var name = field.getName();
        if (target is "Task" or "Event" && name is "WhatId" or "WhoId")
            return g.Fields.TryGetValue(target + "." + name, out var crud) && (crud & Crud.Read) != 0 ? null : false;
        return HiddenLookup(g, target, field) ? false : null;
    }

    internal static bool HiddenLookup(Grant g, string target, DescribeFieldResult field)
    {
        if (g == null || !Strict(g) || field.getType() != DisplayType.REFERENCE || field.isCustom() || !Governed(target)) return false;
        var refs = field.getReferenceTo();
        if (refs.Count != 1) return false;
        var parent = refs[0]?.ToString();
        return parent != null && Governed(parent) && !Can(g, parent, AccessOp.Read);
    }

    internal static bool StrictLookups(Grant g) => g != null && Strict(g);

    internal static bool IsGovernedObject(string name) => name != null && Governed(name);

    // A user without full access to a record learns only their own access to it.
    internal static bool HidesAccess(ID user, SObject record)
    {
        if (current == null || user == current.Id || record?.ApiName == null) return false;
        if (EffectiveFor(current.Id) is not { AdminKnown: true } asker || asker.ModifyAllData) return false;
        if (!Governed(record.ApiName)) return false;
        return (ObjectAccess(asker, record.ApiName) & Crud.ModifyAll) == 0;
    }
}

public partial class SObject
{
    // Unset feature license flags read as false.
    private static void FillUserLicenseFlags(string[] names, IEnumerable<SObject> rows)
    {
        foreach (var name in names)
        {
            if (!name.StartsWith("UserPermissions", StringComparison.OrdinalIgnoreCase) || !SecurityRuntime.IsUserLicenseFlag(name, out var flag)) continue;
            foreach (var row in rows)
                if (row?.ApiName == "User" && row.GetStoredField(flag) == null) row.PutInternal(flag, false);
        }
    }
}

internal static partial class StandardRecordDefaults
{
    private const string Setup = "ViewRoles ViewSetup";
    private const string Users = "AssignPermissionSets DelegatedTwoFactor FreezeUsers ManageInternalUsers ManageIpAddresses ManageLoginAccessPolicies ManagePasswordPolicies ManageProfilesPermissionsets ManageRoles ManageSharing MonitorLoginHistory ResetPasswords ViewAllUsers ViewRoles ViewSetup";
    private const string AllData = "ViewDataLeakageEvents ViewEventLogFiles ViewPlatformEvents ViewPublicDashboards ViewPublicReports ViewRoles ViewSetup";

    private static readonly (string Name, string[] Needs)[] PermissionNeeds = new (string, string)[]
    {
        ("AuthorApex", "ModifyMetadata " + Setup),
        ("ConvertLeads", "EditTask"),
        ("EditBrandTemplates", Setup),
        ("ManageCategories", Setup),
        ("CreateCustomizeReports", "RunReports"),
        ("CreateDashboardFolders", "CreateCustomizeDashboards"),
        ("CreateReportFolders", "CreateCustomizeReports RunReports"),
        ("CustomizeApplication", "ManageCustomPermissions ManageTranslation " + Setup),
        ("DeleteActivatedContract", "ActivateContract"),
        ("EditActivatedOrders", "ActivateOrder"),
        ("EditMyDashboards", "CreateCustomizeDashboards"),
        ("EditMyReports", "CreateCustomizeReports RunReports"),
        ("EditPublicFilters", "CreateCustomizeFilters"),
        ("EditPublicTemplates", Setup),
        ("EmailMass", "EditTask EmailSingle"),
        ("EmailSingle", "EditTask"),
        ("ExportReport", "RunReports"),
        ("ManageAuthProviders", Users + " AuthorApex ManageUsers ModifyMetadata"),
        ("ManageBusinessHourHolidays", Setup),
        ("ManageCallCenters", Setup),
        ("ManageCategories", Setup),
        ("ManageCustomReportTypes", Setup),
        ("ManageDashbdsInPubFolders", "CreateCustomizeDashboards CreateDashboardFolders EditMyDashboards ViewPublicDashboards"),
        ("ManageDataCategories", "ViewDataCategories " + Setup),
        ("ManageInteraction", Setup),
        ("ManageReportsInPubFolders", "CreateCustomizeReports CreateReportFolders EditMyReports RunReports ViewPublicReports"),
        ("ManageTranslation", Setup),
        ("ManageUsers", Users),
        ("ModifyAllData", AllData + " AssignTopics ConnectOrgToEnvironmentHub ConvertLeads CreateCustomizeDashboards CreateCustomizeFilters CreateCustomizeReports CreateDashboardFolders CreateReportFolders CreateTopics DeleteTopics EditEvent EditMyDashboards EditMyReports EditPublicDocuments EditPublicFilters EditPublicTemplates EditTask EditTopics ImportLeads ManageCategories ManageDashbdsInPubFolders ManageNetworks ManageReportsInPubFolders ModifyMetadata RunReports SolutionImport TransferAnyEntity TransferAnyLead UseTeamReassignWizards ViewAllData"),
        ("ModifyMetadata", Setup),
        ("NewReportBuilder", "RunReports"),
        ("ResetPasswords", Setup),
        ("ScheduleReports", "RunReports"),
        ("SubscribeToLightningReports", "RunReports"),
        ("ViewAllData", AllData),
        ("ViewDataCategories", Setup),
        ("ViewSetup", "ViewRoles"),
    }.Select(p => (p.Item1, p.Item2.Split(' ').OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray())).ToArray();

    // A permission's prerequisites are reported before the permission itself.
    private static readonly (string Name, string[] Needs)[] PermissionOrder = OrderPermissions();

    private static (string Name, string[] Needs)[] OrderPermissions()
    {
        var order = new global::System.Collections.Generic.List<(string Name, string[] Needs)>();
        var seen = new HashSet<string>();
        void Visit(string name)
        {
            if (!seen.Add(name)) return;
            var entry = PermissionNeeds.FirstOrDefault(p => p.Name == name);
            if (entry.Needs == null) return;
            foreach (var need in entry.Needs) Visit(need);
            order.Add(entry);
        }
        foreach (var (name, _) in PermissionNeeds) Visit(name);
        return order.ToArray();
    }

    // User permissions written to a permission set must come with the permissions they depend on.
    internal static Database.Error CheckPermissionNeeds(SObject r, bool inserting)
    {
        if (r?.ApiName != "PermissionSet" || inserting && r.Id != null || LenientWrites) return null;
        if (!r.FlatFields.Keys.Any(k => k.StartsWith("Permissions", StringComparison.OrdinalIgnoreCase))) return null;
        var stored = inserting || r.Id == null ? null : CorpusApiRuntime.Stored(r.Id);
        if (!inserting && (stored == null || r.Id.to15().StartsWith("0PSSEC", StringComparison.Ordinal))) return null;
        var row = stored ?? r;
        if (row.GetStoredField("PermissionSetGroupId") != null || GeneratedFieldAccess.Flag(row.GetStoredField("IsOwnedByProfile")) == true) return null;
        bool Holds(string p) => GeneratedFieldAccess.Flag(r.FlatFields.TryGetValue("Permissions" + p, out var v) && v != null ? v : stored?.GetStoredField("Permissions" + p)) == true;
        foreach (var (name, needs) in PermissionOrder)
        {
            if (!Holds(name)) continue;
            var missing = needs.Where(n => !Holds(n)).ToArray();
            if (missing.Length > 0) return Integrity($"Permission {name} depends on permission(s): {string.Join(", ", missing)}");
        }
        return CheckObjectNeeds(inserting ? null : r.Id, Holds);
    }
}
