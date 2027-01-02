namespace Apex.System;

// Custom setting and custom metadata behavior observed on a live org.
internal static partial class Wide16CSettings
{
    private static readonly string[] Audit = { "Id", "CreatedById", "CreatedDate", "LastModifiedById", "LastModifiedDate", "SystemModstamp" };

    internal static bool IsSetting(SObject r) => r?.ApiName != null && r.ApiName.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(SchemaCatalog.GetCustomSettingsType(r.ApiName));

    private static string Level(string id) => id == null || id.Length is not (15 or 18) ? null : id[..3] switch
    {
        "005" => "User", "00e" => "Profile", "00D" => "Organization", _ => null,
    };

    private static string Text(object v) => v == null ? null : Convert.ToString(ApexBoxing.Unbox(v));

    internal static void CheckOwner(string owner, bool allowNull)
    {
        if (owner == null && allowNull) return;
        if (Level(owner) == null) throw new InvalidParameterValueException("Invalid SetupOwner for Custom Settings: " + owner);
    }

    private static string OwnerOf(SObject r) => Text(r.GetStoredField("SetupOwnerId")) ?? Text(UserInfo.getOrganizationId());

    // Rows that name their owner in Name keep that older local convention.
    private static bool Legacy(SObject r) => r.GetStoredField("SetupOwnerId") == null && CustomSettingRuntime.LooksLikeId(r.GetStoredField("Name") as string);

    internal static string OwnerKey(SObject r) => Legacy(r) ? null : OwnerOf(r)?[..15];

    internal static void AfterInsert(SObject stored)
    {
        if (!IsSetting(stored)) return;
        if (SchemaCatalog.IsListCustomSetting(stored.ApiName))
        {
            if (stored.GetStoredField("SetupOwnerId") == null) stored.put("SetupOwnerId", UserInfo.getOrganizationId());
            return;
        }
        if (Legacy(stored)) return;
        var owner = OwnerOf(stored);
        if (stored.GetStoredField("SetupOwnerId") == null)
        {
            stored.put("SetupOwnerId", UserInfo.getOrganizationId());
            if (stored.Id != null) { stored.put("Name", stored.Id.to15()); return; }
        }
        if (Level(owner) is { } level && ObjectMetadata.For(stored.ApiName)?.Label is { } label) stored.put("Name", label + " (" + level + ")");
    }

    internal static SObject Shape(SObject row, bool inherited)
    {
        if (row == null) return null;
        row.DropField("OwnerId");
        row.DropField("RecordTypeId");
        if (inherited) foreach (var f in Audit) row.DropField(f);
        return row;
    }

    internal static IEnumerable<string> MetadataFields(IEnumerable<string> names, string type) => names.Where(n => !Wide16CDescribe.Hidden(type, n));

    // getInstance and getAll return at most 255 characters of each field.
    internal static T Truncate<T>(T row) where T : SObject
    {
        if (row == null) return null;
        var copy = row;
        foreach (var f in row.getPopulatedFieldsAsMap().ToArray())
        {
            if (f.Value is not string { Length: > 255 } s || !f.Key.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) continue;
            if (ReferenceEquals(copy, row)) copy = row.CopyRecord() as T ?? row;
            copy.put(f.Key, s[..255]);
        }
        return copy;
    }

    internal static void SeedMetadata(SObject row)
    {
        if (row.GetStoredField("Language") == null && SoqlCompat.Field(row.ApiName, "Language") != null) row.put("Language", "en_US");
    }
}

internal static partial class FieldConstraints
{
    internal sealed partial class Batch
    {
        private void CheckSetting(SObject record, SObject prior, List<Database.Error> errors)
        {
            if (!Wide16CSettings.IsSetting(record)) return;
            if (SchemaCatalog.IsListCustomSetting(record.ApiName))
            {
                if (Wide16CSettings.Wide23DForeignListOwner(record)) errors.add(Error(StatusCode.FIELD_INTEGRITY_EXCEPTION, "field integrity exception: SetupOwnerId (id value of incorrect type)", "SetupOwnerId"));
                if (prior != null && !record.isSet("Name")) return;
                var name = record.GetStoredField("Name") as string;
                if (IsBlank(name)) errors.add(Error(StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [Name]", "Name"));
                else if (name.Length > 38) errors.add(Error(StatusCode.FIELD_INTEGRITY_EXCEPTION, "Custom Setting Name too long.", "Name"));
                return;
            }
            if ((prior != null ? Wide16CSettings.Wide23DMovedOwner(record, prior) : Wide16CSettings.OwnerKey(record)) is not { } key) return;
            var full = Convert.ToString(ApexBoxing.Unbox(record.GetStoredField("SetupOwnerId")) ?? UserInfo.getOrganizationId());
            if (key[..3] is not ("005" or "00e" or "00D"))
            {
                errors.add(Error(StatusCode.FIELD_INTEGRITY_EXCEPTION, "Location: id value of incorrect type: " + full, "SetupOwnerId"));
                return;
            }
            if (SettingOwners(record.ApiName).ContainsKey(key))
                errors.add(Error("DUPLICATE_VALUE", "duplicate value found: SetupOwnerId duplicates value on record with id: " + full, null));
        }

        private void AcceptSetting(SObject record, SObject prior)
        {
            if (Wide16CSettings.IsSetting(record) && SchemaCatalog.IsHierarchyCustomSetting(record.ApiName) && (prior != null ? Wide16CSettings.Wide23DMovedOwner(record, prior) : Wide16CSettings.OwnerKey(record)) is { } key)
            {
                SettingOwners(record.ApiName)[key] = key;
                if (prior != null) Wide16CSettings.Wide23DMoving(prior);
            }
        }

        private Dictionary<string, string> SettingOwners(string type)
        {
            var cacheKey = type + ".SetupOwnerId";
            if (taken.TryGetValue(cacheKey, out var owners)) return owners;
            owners = taken[cacheKey] = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in LocalDatabase.QueryHandler?.Invoke("SELECT Id, Name, SetupOwnerId FROM " + type, new Map<string, object>()) ?? new List<SObject>())
                if (Wide16CSettings.OwnerKey(row) is { } key) owners[key] = key;
            return owners;
        }
    }
}
