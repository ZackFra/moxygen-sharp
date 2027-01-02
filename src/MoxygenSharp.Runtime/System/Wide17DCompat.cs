using System.Xml.Linq;

namespace Apex.System;

// Administration of users, groups, roles and permission sets by non-administrators, observed on a live org.
public static partial class SecurityRuntime
{
    private sealed partial class Definition
    {
        public bool DeclaresPermissions;
        public string License;
    }

    internal sealed partial class Grant
    {
        // The profile's administrative permissions are known, so setup DML rules apply.
        public bool AdminKnown;
    }

    private static readonly HashSet<string> KnownProfiles = new(StringComparer.OrdinalIgnoreCase)
    {
        StandardProfile, MarketingProfile, MinimumProfile, "Read Only", "ReadOnly", "Contract Manager", "ContractManager",
        "Solution Manager", "SolutionManager", "Standard Platform User", "StandardAul"
    };

    private static readonly HashSet<string> UserLicenseFlags = new(
        "CallCenterAutoLogin InteractionUser JigsawProspectingUser KnowledgeUser MarketingUser OfflineUser SFContentUser SiteforceContributorUser SiteforcePublisherUser SupportUser WorkDotComUserFeature"
            .Split(' ').Select(n => "UserPermissions" + n), StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> AdminUserFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "FederationIdentifier", "IndividualId", "JigsawImportLimitOverride", "ManagerId", "ProfileId",
        "UserPreferencesJigsawListUser", "UserPreferencesPreviewLightning"
    };

    private static void ReadWide17DAccess(Definition d, XElement root)
    {
        d.DeclaresPermissions = root.Elements().Any(e => e.Name.LocalName == "userPermissions");
        d.License = Text(root, "userLicense");
        ReadWide19DAccess(d, root);
    }

    private static void AddWide17DAccess(Grant grant, SObject set, Definition d)
    {
        if (d is not { IsProfile: true }) return;
        if (KnownProfiles.Contains(d.Name)) grant.AdminKnown = true;
        else if (d.DeclaresPermissions && ProfileUserType(d.Name) == "Standard" && d.License is null or "Salesforce" or "Salesforce Platform" or "Force.com - App Subscription")
            grant.AdminKnown = true;
        AddWide19DAccess(grant, d);
    }

    private static bool Manages(Grant g, string permission) => g.Holds("ManageUsers") || g.Holds(permission);

    internal static bool ManagesUsers(Grant g) => g == null || Manages(g, "ManageInternalUsers");

    // ManageUsers implies every permission it depends on.
    private static Crud? Wide17DAccess(Grant g, string name)
    {
        if (!g.AdminKnown || name.Length > 24 || name.Contains("__")) return null;
        var setup = g.ViewSetup || g.ViewAllData || g.Holds("ManageUsers") || g.Holds("CustomizeApplication");
        var read = setup ? Crud.Read : Crud.None;
        switch (name.ToLowerInvariant())
        {
            case "user": return Rcu;
            case "groupmember": return Crud.Read | Crud.Create | Crud.Delete;
            case "group": return g.Holds("ManageUsers") ? Crud.All : Crud.Read | Crud.Delete;
            case "permissionsetassignment": return Manages(g, "AssignPermissionSets") ? Crud.All : read;
            case "permissionset": return Manages(g, "ManageProfilesPermissionsets") ? Crud.All : g.Holds("AssignPermissionSets") ? Crud.Read : read;
            case "objectpermissions": case "fieldpermissions": return read;
            case "userrole":
                if (!(g.Standard || setup || g.Holds("ViewRoles"))) return Crud.None;
                return Manages(g, "ManageRoles") ? Crud.All : Crud.Read;
        }
        return null;
    }

    internal static bool IsAdminObject(string name) => name is "User" or "GroupMember" or "Group" or "PermissionSetAssignment" or "PermissionSet" or "ObjectPermissions" or "FieldPermissions" or "UserRole";

    private static bool? Wide17DField(Grant g, string target, DescribeFieldResult field, AccessOp op)
    {
        if (!g.AdminKnown || !Same(target, "User")) return null;
        var name = field.getName();
        if (HiddenUserFields.Contains(name) && !(g.ViewSetup || g.ViewAllData || g.Holds("ManageUsers") || g.Holds("CustomizeApplication"))) return false;
        if (op == AccessOp.Read) return null;
        if (AdminUserFields.Contains(name) || UserLicenseFlags.Contains(name)) return ManagesUsers(g);
        return HiddenUserFields.Contains(name) ? true : null;
    }

    internal static bool IsUserLicenseFlag(string name, out string canonical) => UserLicenseFlags.TryGetValue(name, out canonical);

    internal static bool IsInternalUser(SObject user)
    {
        var type = Convert.ToString(user?.GetStoredField("UserType"));
        if (!string.IsNullOrEmpty(type) && !Same(type, "Standard")) return false;
        if (user?.GetStoredField("ContactId") != null) return false;
        var profile = DataCompatRuntime.AsId(user?.GetStoredField("ProfileId"));
        return profile == null || profile == AdminProfileId || Same(Convert.ToString(Stored(profile)?.GetStoredField("UserType")) is { Length: > 0 } t ? t : "Standard", "Standard");
    }

    // The Salesforce Platform license exists once a profile that uses it does.
    private static ID LicenseFor(SObject profile, ID fallback)
    {
        var name = Convert.ToString(profile.GetStoredField("Name"));
        var declared = DeclaredLicense(name);
        if (!Same(declared, "Salesforce Platform") && !Same(name, "Standard Platform User") && !Same(name, "StandardAul")) return DeclaredLicenseFor(declared, fallback);
        var id = ID.valueOf("100000000000002");
        if (Stored(id) == null)
        {
            var license = new Apex.SObjects.UserLicense { Id = id, Name = "Salesforce Platform", LicenseDefinitionKey = "AUL", Status = "Active", TotalLicenses = 10, UsedLicenses = 0 };
            license.put("MasterLabel", "Salesforce Platform");
            LocalDatabase.StoreHandler(license);
        }
        return id;
    }

    // A bound profile name seeds the same profiles a literal does.
    private static void SeedBoundProfile(object value)
    {
        if (emitProfile == null || value is not string { Length: > 10 and < 30 } name) return;
        foreach (var extra in ExtraProfiles)
            if (Same(extra, name)) { Seed(); SeedNamedProfiles("Profile " + extra); }
    }

    private static void LicenseNamedProfile(SObject profile)
    {
        var fallback = ID.valueOf("100000000000001");
        if (Stored(fallback) != null) profile.put("UserLicenseId", LicenseFor(profile, fallback));
    }
}

internal static partial class StandardRecordDefaults
{
    internal static bool LenientWrites => lenient > 0 || CorpusApiRuntime.IsDeletedHandler == null;

    // The platform ignores ProfileId on a user that a non-administrator inserts.
    internal static Database.Error MissingUserFieldsWithoutProfile(SObject r)
    {
        var copy = r.CopyRecord();
        copy.DropField("ProfileId");
        return MissingUserFields(copy) ?? Missing("ProfileId");
    }
}

internal static partial class SecurityEnforcement
{
    private static Database.Error Wide17DRefusal(SecurityRuntime.Grant grant, Dml dml, string target, Database.Error error) =>
        dml == Dml.Delete && grant.AdminKnown && SecurityRuntime.IsAdminObject(target) && error.message.StartsWith("DML operation ", StringComparison.Ordinal)
            ? new Database.Error { statusCode = StatusCode.DELETE_FAILED, message = error.message }
            : error;
}

public static partial class SharingRuntime
{
    private static bool Wide17DTarget(SObject r) => r?.ApiName is "User" or "Group" or "GroupMember";

    private static Database.Error Wide17DError(string code, string message, string field = null)
    {
        var e = new Database.Error { statusCode = code, message = message };
        if (field != null) e.AddField(field);
        return e;
    }

    // Users, groups and group members enforce administrative permissions in system mode too.
    internal static List<T> Wide17DDml<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> run) where T : Database.SaveResult, new()
    {
        if (records == null || records.Count == 0 || nested > 0 || operation == "undelete" || !Wide17DTarget(records[0]) || StandardRecordDefaults.LenientWrites)
            return Wide19DDml(records, allOrNone, operation, run);
        var grant = SecurityRuntime.HasRunAsUser ? SecurityRuntime.Effective() : null;
        if (grant != null && !grant.AdminKnown) return Wide19DDml(records, allOrNone, operation, run);
        if (grant == null && (operation is not ("update" or "upsert") || records[0].ApiName != "User")) return Wide19DDml(records, allOrNone, operation, run);

        Database.Error[] errors = null;
        for (var i = 0; i < records.Count; i++)
        {
            if (!Wide17DTarget(records[i])) continue;
            var error = Wide17DCheck(grant, records[i], operation);
            if (error == null) continue;
            if (allOrNone) throw TriggerDispatcher.DmlFailure(operation, i, records[i].Id?.ToString(), error);
            (errors ??= new Database.Error[records.Count])[i] = error;
        }
        if (errors == null) return Wide19DDml(records, allOrNone, operation, run);
        var allowed = new List<SObject>(records.Where((_, i) => errors[i] == null));
        var done = allowed.Count > 0 ? Wide19DDml(allowed, false, operation, run) : new List<T>();
        var results = new List<T>();
        var next = 0;
        foreach (var error in errors)
        {
            if (error == null) { results.add(done.get(next++)); continue; }
            var failed = new T { success = false };
            failed.errors.add(error);
            results.add(failed);
        }
        return results;
    }

    private static Database.Error Wide17DCheck(SecurityRuntime.Grant grant, SObject r, string operation)
    {
        var inserting = operation == "insert" || operation == "upsert" && r.Id == null;
        if (r.ApiName != "User")
        {
            if (grant == null || grant.Holds("ManageUsers")) return null;
            if (!inserting && (r.Id == null || SecurityRuntime.Stored(r.Id) == null || CorpusApiRuntime.IsDeleted(r.Id))) return null;
            return Wide17DError(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, "insufficient access rights on cross-reference id");
        }
        if (operation == "delete") return null;
        var manages = SecurityRuntime.ManagesUsers(grant);
        var id = r.Id;
        if (inserting)
        {
            if (id != null || r.GetStoredField("ContactId") != null) return null;
            if (operation == "upsert" && r.GetStoredField("Username") is string username &&
                CorpusApiRuntime.All("User").FirstOrDefault(u => SecurityRuntime.Same(u.GetStoredField("Username") as string, username)) is { } match)
                id = match.Id;
            else return manages ? null : StandardRecordDefaults.MissingUserFieldsWithoutProfile(r);
        }
        if (id == null) return null;
        var self = id == SecurityRuntime.UserId;
        var stored = SecurityRuntime.Stored(id);
        if (!self)
        {
            if (manages || stored == null) return null;
            return Wide17DError(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, "insufficient access rights on cross-reference id: " + id.to15());
        }
        if (!manages)
            foreach (var (key, value) in r.FlatFields)
                if (value != null && SecurityRuntime.IsUserLicenseFlag(key, out var flag))
                    return Wide17DError(StatusCode.INVALID_FIELD_FOR_INSERT_UPDATE,
                        $"Unable to create/update fields: {flag}. Please check the security settings of this field and verify that it is read/write for your profile or permission set.", flag);
        if (r.GetStoredField("IsActive") is { } active && GeneratedFieldAccess.Flag(active) == false && !SecurityRuntime.IsAutomatedProcess &&
            (stored == null || GeneratedFieldAccess.Flag(stored.GetStoredField("IsActive")) != false && SecurityRuntime.IsInternalUser(stored)))
            return Wide17DError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "To self-deactivate, the org must enable the user self-deactivation setting and the usertype must be external.", "IsActive");
        return null;
    }
}

public partial class Database
{
    private static bool Wide17DNoId(SObject record, SaveResult result) =>
        result.errors?.FirstOrDefault()?.statusCode == StatusCode.ENTITY_IS_DELETED || record.ApiName is "User" or "Group" && result.errors?.FirstOrDefault()?.statusCode == StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY;
}
