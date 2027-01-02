using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class SchemaCatalog
{
    internal static void EnsureFlag(string type, string name)
    {
        if (!Types.TryGetValue(type, out var set)) return;
        var map = set.getDescribe().fields.getMap();
        if (!map.containsKey(name)) map.put(name, new SObjectField(new DescribeFieldResult(Field(type, name, DisplayType.BOOLEAN), set)));
    }
}

public static partial class SecurityRuntime
{
    private static readonly Regex UserPermissionField = new(@"(?<![\w])Permissions([A-Za-z0-9]+)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly HashSet<string> ObjectFlags = new(StringComparer.OrdinalIgnoreCase) { "Read", "Create", "Edit", "Delete", "ViewAllRecords", "ModifyAllRecords" };
    private static readonly HashSet<string> CommonFlags = new(StringComparer.OrdinalIgnoreCase) { "ApiEnabled", "RunReports", "EditTask", "EditEvent", "ViewSetup", "ChatterInternalUser", "LightningExperienceUser", "ActivitiesAccess" };

    public static void FillLicenses(ID license)
    {
        foreach (var profile in All("Profile"))
        {
            if (profile.GetStoredField("UserLicenseId") != null) continue;
            profile.put("UserLicenseId", LicenseFor(profile, license));
            LocalDatabase.StoreHandler(profile);
        }
    }

    // Fills the Permissions* flags a query names on Profile and PermissionSet rows.
    public static void FillUserPermissions(string query)
    {
        if (query == null || query.IndexOf("Permissions", StringComparison.OrdinalIgnoreCase) < 0) return;
        var flags = UserPermissionField.Matches(query).Select(m => m.Groups[1].Value).Where(f => !ObjectFlags.Contains(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (flags.Count == 0) return;
        foreach (var flag in flags)
        {
            SchemaCatalog.EnsureFlag("Profile", "Permissions" + flag);
            SchemaCatalog.EnsureFlag("PermissionSet", "Permissions" + flag);
        }
        foreach (var (id, d) in BySet.ToList())
        {
            var set = Stored(id);
            if (set == null) continue;
            var admin = d.IsProfile && Same(d.Name, AdminProfile);
            var profile = d.IsProfile ? Stored(DataCompatRuntime.AsId(set.get("ProfileId"))) : null;
            foreach (var flag in flags)
            {
                var on = (admin && !RestrictiveFlags.Contains(flag)) || d.UserPermissions.Contains(flag) || (d.Standard && CommonFlags.Contains(flag));
                set.put("Permissions" + flag, on);
                profile?.put("Permissions" + flag, on);
            }
            LocalDatabase.StoreHandler(set);
            if (profile != null) LocalDatabase.StoreHandler(profile);
        }
    }
}
