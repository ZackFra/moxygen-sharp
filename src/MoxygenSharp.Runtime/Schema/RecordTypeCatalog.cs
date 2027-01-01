using System.Security.Cryptography;
using System.Text;
using Apex.SObjects;

namespace Apex.System;

public sealed class RecordTypeDef
{
    public string ObjectName { get; init; }
    public string DeveloperName { get; init; }
    public string Label { get; init; }
    public bool Active { get; init; }
    public string Description { get; init; }
    public bool Master { get; init; }
    public ID Id { get; init; }
}

public static class RecordTypeCatalog
{
    public const string AccountMasterId = "012000000000000AAA";
    private static readonly object Gate = new();
    private static readonly Dictionary<string, List<RecordTypeDef>> Custom = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string objectName, string developerName, string label, bool active, string description)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(developerName))
        {
            return;
        }

        if (string.Equals(developerName, "Master", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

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
                Id = ID.valueOf(StableId(objectName, developerName))
            });
        }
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
            Id = ID.valueOf(MasterId(name))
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
