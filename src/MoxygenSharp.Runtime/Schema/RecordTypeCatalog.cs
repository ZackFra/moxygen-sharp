using System.Security.Cryptography;
using System.Text;
using Apex.SObjects;

namespace Apex.System;

public sealed class RecordTypePicklistValue
{
    public string Value { get; init; }
    public bool Default { get; init; }

    public RecordTypePicklistValue()
    {
    }

    public RecordTypePicklistValue(string value, bool isDefault)
    {
        Value = value;
        Default = isDefault;
    }
}

public sealed class RecordTypePicklistField
{
    public string FieldName { get; init; }
    public RecordTypePicklistValue[] Values { get; init; }

    public RecordTypePicklistField()
    {
    }

    public RecordTypePicklistField(string fieldName, RecordTypePicklistValue[] values)
    {
        FieldName = fieldName;
        Values = values ?? Array.Empty<RecordTypePicklistValue>();
    }
}

public sealed class RecordTypeDef
{
    public string ObjectName { get; init; }
    public string DeveloperName { get; init; }
    public string Label { get; init; }
    public bool Active { get; init; }
    public string Description { get; init; }
    public bool Master { get; init; }
    public ID Id { get; init; }
    public RecordTypePicklistField[] Picklists { get; init; }
}

public static partial class RecordTypeCatalog
{
    public const string AccountMasterId = "012000000000000AAA";
    private static readonly object Gate = new();
    private static readonly Dictionary<string, List<RecordTypeDef>> Custom = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string objectName, string developerName, string label, bool active, string description)
    {
        Register(objectName, developerName, label, active, description, null);
    }

    public static void Register(string objectName, string developerName, string label, bool active, string description, RecordTypePicklistField[] picklists)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(developerName))
        {
            return;
        }

        if (string.Equals(developerName, "Master", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        objectName = PersonOwner(objectName, developerName);
        lock (Gate)
        {
            if (!Custom.TryGetValue(objectName, out var list))
            {
                list = new List<RecordTypeDef>();
                Custom[objectName] = list;
            }

            list.RemoveAll(item => string.Equals(item.DeveloperName, developerName, StringComparison.OrdinalIgnoreCase));
            list.Add(new RecordTypeDef
            {
                ObjectName = objectName,
                DeveloperName = developerName,
                Label = string.IsNullOrWhiteSpace(label) ? developerName : label,
                Active = active,
                Description = description,
                Master = false,
                Id = ID.valueOf(StableId(objectName, developerName)),
                Picklists = picklists ?? Array.Empty<RecordTypePicklistField>()
            });
        }
    }

    // Salesforce Apex: isAvailable() is true when the current user can use the
    // record type while creating a record. Profile recordTypeVisibilities supply
    // that assignment. An inactive type stays unavailable even when visible.
    // Master stays available when it is the only type on the object.
    // If no current-profile metadata was loaded, active types stay available.
    public static bool IsAvailable(RecordTypeDef info)
    {
        if (info == null || !info.Active)
        {
            return false;
        }

        if (!ProfileRecordTypeCatalog.Loaded)
        {
            return true;
        }

        if (info.Master && !HasCustomTypes(info.ObjectName))
        {
            return true;
        }

        if (!ProfileRecordTypeCatalog.HasAssignmentsFor(info.ObjectName))
        {
            return true;
        }

        return ProfileRecordTypeCatalog.IsVisible(IsPerson(info) ? "PersonAccount" : info.ObjectName, info.DeveloperName);
    }

    // isDefaultRecordTypeMapping() is the current user's default record type.
    // Profile metadata field default marks that mapping. Missing profile
    // metadata, or a profile with no visibilities for the object, keeps Master.
    public static bool IsDefaultRecordTypeMapping(RecordTypeDef info)
    {
        if (info == null)
        {
            return false;
        }

        if (!ProfileRecordTypeCatalog.Loaded || !ProfileRecordTypeCatalog.HasAssignmentsFor(info.ObjectName))
        {
            return info.Master;
        }

        return ProfileRecordTypeCatalog.IsDefault(info.ObjectName, info.DeveloperName);
    }

    public static bool HasCustomTypes(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName))
        {
            return false;
        }

        lock (Gate)
        {
            return Custom.TryGetValue(objectName, out var list) && list.Count > 0;
        }
    }

    // Salesforce exposes RecordTypeId only after at least one custom record type
    // exists. Insert defaulting then uses the available default mapping.
    public static ID InsertDefaultId(string objectName)
    {
        if (!HasCustomTypes(objectName))
        {
            return null;
        }

        foreach (var def in InfosFor(objectName))
        {
            var info = new RecordTypeInfo(def);
            if (info.isDefaultRecordTypeMapping() && info.isAvailable())
            {
                return info.getRecordTypeId();
            }
        }

        return null;
    }

    public static RecordTypeDef Find(string objectName, string recordTypeId)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(recordTypeId))
        {
            return null;
        }

        ID id;
        try
        {
            id = ID.valueOf(recordTypeId);
        }
        catch (Exception)
        {
            return null;
        }

        foreach (var info in InfosFor(objectName))
        {
            if (info.Id == id)
            {
                return info;
            }
        }

        return null;
    }

    public static RecordTypePicklistField PicklistFor(RecordTypeDef recordType, string fieldName)
    {
        if (recordType?.Picklists == null || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        foreach (var picklist in recordType.Picklists)
        {
            if (string.Equals(picklist.FieldName, fieldName, StringComparison.OrdinalIgnoreCase))
            {
                return picklist;
            }
        }

        return null;
    }

    public static IReadOnlyList<RecordTypeDef> InfosFor(string objectName)
    {
        var rows = new List<RecordTypeDef> { MasterFor(objectName) };
        lock (Gate)
        {
            if (!string.IsNullOrWhiteSpace(objectName) && Custom.TryGetValue(objectName, out var custom))
            {
                rows.AddRange(custom.OrderBy(item => item.DeveloperName, StringComparer.OrdinalIgnoreCase));
            }
        }

        return rows;
    }

    public static IReadOnlyList<RecordTypeDef> AllQueryRows()
    {
        AddImpliedPersonType();
        var rows = new List<RecordTypeDef>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in SchemaCatalog.GlobalDescribe())
        {
            if (SkipObject(pair.Key))
            {
                continue;
            }

            foreach (var info in InfosFor(pair.Key))
            {
                var key = info.ObjectName + ":" + info.DeveloperName;
                if (seen.Add(key))
                {
                    rows.Add(info);
                }
            }
        }

        lock (Gate)
        {
            foreach (var objectName in Custom.Keys)
            {
                if (seen.Any(item => item.StartsWith(objectName + ":", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                foreach (var info in InfosFor(objectName))
                {
                    var key = info.ObjectName + ":" + info.DeveloperName;
                    if (seen.Add(key))
                    {
                        rows.Add(info);
                    }
                }
            }
        }

        return rows;
    }

    public static RecordType ToRecord(RecordTypeDef info)
    {
        var record = new RecordType
        {
            Id = info.Id,
            Name = info.Label,
            DeveloperName = info.DeveloperName,
            SobjectType = info.ObjectName,
            IsActive = info.Active,
            Description = info.Description
        };
        if (AnyPersonType && info.ObjectName == "Account") record.put("IsPersonType", IsPerson(info));
        return record;
    }

    private static RecordTypeDef MasterFor(string objectName)
    {
        var name = string.IsNullOrWhiteSpace(objectName) ? "Account" : objectName;
        return new RecordTypeDef
        {
            ObjectName = name,
            DeveloperName = "Master",
            Label = "Master",
            Active = true,
            Description = null,
            Master = true,
            Id = ID.valueOf(MasterId(name)),
            Picklists = Array.Empty<RecordTypePicklistField>()
        };
    }

    private static string MasterId(string objectName) =>
        string.Equals(objectName, "Account", StringComparison.OrdinalIgnoreCase)
            ? AccountMasterId
            : StableId(objectName, "Master");

    private static bool SkipObject(string objectName) =>
        string.Equals(objectName, "AggregateResult", StringComparison.OrdinalIgnoreCase)
        || string.Equals(objectName, "Name", StringComparison.OrdinalIgnoreCase);

    private static string StableId(string objectName, string developerName)
    {
        var seed = (objectName ?? string.Empty) + ":" + (developerName ?? string.Empty);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed.ToLowerInvariant()));
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789abcdefghijklmnopqrstuvwxyz";
        var chars = new char[12];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = alphabet[hash[i] % alphabet.Length];
        }

        var id15 = "012" + new string(chars);
        if (string.Equals(id15, "012000000000000", StringComparison.OrdinalIgnoreCase))
        {
            id15 = "012000000000001";
        }

        return id15;
    }
}
