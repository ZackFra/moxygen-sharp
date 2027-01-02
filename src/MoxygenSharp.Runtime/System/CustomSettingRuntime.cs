using System;

namespace Apex.System;

// Hierarchy custom settings merge field values from organization, profile, and user rows.
// getValues returns only the row for that owner. getInstance merges lower levels over higher ones.
// A row with no SetupOwnerId is the organization default, as when Salesforce inserts one. SetupOwnerId is the Salesforce owner when it is set.
// List custom settings are keyed by Name. getInstance(name) and getValues(name) return that row,
// or null when the name is missing. getAll returns a map of Name to row. List rows are not merged.
public static class CustomSettingRuntime
{
    public static SObject GetInstance(string apiName) => GetInstance(apiName, IdText(UserInfo.getUserId()));

    public static SObject GetInstance(string apiName, string owner)
    {
        Wide16CSettings.CheckOwner(owner, true);
        var ownerId = string.IsNullOrWhiteSpace(owner) ? IdText(UserInfo.getUserId()) : owner.Trim();
        var rows = LoadRows(apiName);
        var organizationId = IdText(UserInfo.getOrganizationId());
        var organizationRow = FindOwner(rows, organizationId, true);

        if (IsProfileId(ownerId))
        {
            var profileRow = FindOwner(rows, ownerId, false);
            return Merge(apiName, ownerId, profileRow, organizationRow, null);
        }

        var userId = ownerId;
        var profileId = ProfileIdForUser(userId);
        var userRow = FindOwner(rows, userId, false);
        var profileOwned = string.IsNullOrWhiteSpace(profileId) ? null : FindOwner(rows, profileId, false);
        return Merge(apiName, userId, userRow, profileOwned, organizationRow);
    }

    public static SObject GetOrgDefaults(string apiName)
    {
        var organizationRow = FindOwner(LoadRows(apiName), IdText(UserInfo.getOrganizationId()), true);
        if (organizationRow != null)
        {
            return Copy(apiName, organizationRow);
        }

        var empty = Empty(apiName, true);
        empty?.put("SetupOwnerId", UserInfo.getOrganizationId());
        return empty;
    }

    public static SObject GetValues(string apiName, string owner)
    {
        Wide16CSettings.CheckOwner(owner, false);
        if (string.IsNullOrWhiteSpace(owner))
        {
            return null;
        }

        var row = FindOwner(LoadRows(apiName), owner.Trim(), false);
        return row == null ? null : Copy(apiName, row);
    }

    public static SObject GetListValue(string apiName, string dataSetName)
    {
        if (string.IsNullOrWhiteSpace(dataSetName))
        {
            return null;
        }

        var wanted = dataSetName.Trim();
        foreach (var row in LoadRows(apiName))
        {
            var name = Convert.ToString(row.GetStoredField("Name") ?? row.Peek("Name"));
            if (string.Equals(name, wanted, StringComparison.Ordinal))
            {
                return Copy(apiName, row);
            }
        }

        return null;
    }

    public static Map<string, SObject> GetListAll(string apiName)
    {
        var all = new Map<string, SObject>();
        var index = -1;
        foreach (var row in LoadRows(apiName))
        {
            index++;
            var name = Convert.ToString(row.GetStoredField("Name") ?? row.Peek("Name"));
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            if (all.containsKey(name)) throw new ListException("Row with duplicate Name at index: " + index);
            all.put(name, Copy(apiName, row));
        }

        return all;
    }

    private static SObject Merge(string apiName, string ownerId, SObject lowest, SObject middle, SObject highest)
    {
        var merged = Empty(apiName, true);
        Overlay(merged, highest);
        Overlay(merged, middle);
        Overlay(merged, lowest);
        Wide16CSettings.Shape(merged, lowest == null);
        merged.put("SetupOwnerId", ID.valueOf(ownerId));
        return merged;
    }

    // Unset checkboxes read as false.
    private static SObject Empty(string apiName, bool keepDefaults = false)
    {
        var record = SchemaCatalog.NewSObject(apiName);
        var fields = SchemaCatalog.GetType(apiName)?.getDescribe()?.fields?.getMap();
        if (record == null || fields == null) return record;
        foreach (var token in fields.Values)
        {
            var field = token.getDescribe();
            if (field.isCustom() && field.getType() == DisplayType.BOOLEAN)
            {
                // Inserting an empty setting applies the declared checkbox default.
                if (keepDefaults && field.getDefaultValue() is true) continue;
                record.put(field.getName(), false);
            }
        }

        return record;
    }

    private static void Overlay(SObject target, SObject source)
    {
        if (target == null || source == null)
        {
            return;
        }

        foreach (var field in source.getPopulatedFieldsAsMap())
        {
            if (field.Value == null || string.Equals(field.Key, "SetupOwnerId", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            target.put(field.Key, field.Value);
        }
    }

    private static SObject Copy(string apiName, SObject source)
    {
        var copy = Empty(apiName);
        Overlay(copy, source);
        var owner = source.GetStoredField("SetupOwnerId") ?? source.Peek("SetupOwnerId");
        if (owner != null)
        {
            copy.put("SetupOwnerId", owner);
        }

        return Wide16CSettings.Shape(copy, false);
    }

    private static QueryRows LoadRows(string apiName)
    {
        if (string.IsNullOrWhiteSpace(apiName) || SchemaCatalog.GetType(apiName) == null)
        {
            return new QueryRows();
        }

        // Custom setting accessors read the cache and use no SOQL limit.
        return new QueryRows(LocalDatabase.QueryHandler?.Invoke("SELECT " + FieldList(apiName) + " FROM " + apiName, new Map<string, object>()) ?? new List<SObject>());
    }

    private static string FieldList(string apiName)
    {
        var names = new global::System.Collections.Generic.List<string>();
        var fields = SchemaCatalog.GetType(apiName)?.getDescribe()?.fields?.getMap();
        if (fields != null)
        {
            foreach (var name in fields.keySet())
            {
                var describe = fields.get(name)?.getDescribe();
                if (describe?.getName() != null && !names.Contains(describe.getName()))
                {
                    names.Add(describe.getName());
                }
            }
        }

        if (!names.Exists(name => string.Equals(name, "Id", StringComparison.OrdinalIgnoreCase)))
        {
            names.Insert(0, "Id");
        }

        if (!names.Exists(name => string.Equals(name, "Name", StringComparison.OrdinalIgnoreCase)))
        {
            names.Add("Name");
        }

        return string.Join(", ", names);
    }

    private static SObject FindOwner(QueryRows rows, string ownerId, bool organization)
    {
        if (rows == null || string.IsNullOrWhiteSpace(ownerId))
        {
            return null;
        }

        foreach (var row in rows)
        {
            var setupOwner = IdText(row.GetStoredField("SetupOwnerId") ?? row.Peek("SetupOwnerId"));
            var name = Convert.ToString(row.GetStoredField("Name") ?? row.Peek("Name"));
            if (Matches(setupOwner, ownerId) || Matches(name, ownerId))
            {
                return row;
            }

            if (organization && string.IsNullOrWhiteSpace(setupOwner) && !LooksLikeId(name))
            {
                return row;
            }
        }

        return null;
    }

    private static string ProfileIdForUser(string userId)
    {
        if (Matches(userId, IdText(UserInfo.getUserId())))
        {
            return IdText(UserInfo.getProfileId());
        }

        if (string.IsNullOrWhiteSpace(userId) || SchemaCatalog.GetType("User") == null)
        {
            return null;
        }

        var rows = Limits.Unmetered(() => Database.query("SELECT Id, ProfileId FROM User WHERE Id = '" + userId.Replace("'", "\\'") + "'"));
        if (rows == null || rows.Count == 0)
        {
            return null;
        }

        return IdText(rows[0].GetStoredField("ProfileId") ?? rows[0].Peek("ProfileId"));
    }

    private static bool IsProfileId(string value)
    {
        return !string.IsNullOrWhiteSpace(value) && value.StartsWith("00e", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool LooksLikeId(string name) => name != null && name.Length is 15 or 18 && name.All(char.IsLetterOrDigit) && name.Any(char.IsDigit);

    private static bool Matches(string value, string expected)
    {
        if (string.IsNullOrWhiteSpace(value) || string.IsNullOrWhiteSpace(expected))
        {
            return false;
        }

        if (string.Equals(value, expected, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return value.Length >= 15 && expected.Length >= 15
            && string.Equals(value.Substring(0, 15), expected.Substring(0, 15), StringComparison.OrdinalIgnoreCase);
    }

    private static string IdText(object value)
    {
        if (value is ID id)
        {
            return id.ToString();
        }

        var text = Convert.ToString(value);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
