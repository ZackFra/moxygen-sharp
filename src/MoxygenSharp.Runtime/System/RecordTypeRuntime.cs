using System;

namespace Apex.System;

// Insert defaulting follows Salesforce create behavior: a blank RecordTypeId
// receives the available default mapping before before-insert triggers run.
// That mapping comes from the current profile recordTypeVisibilities default
// when profile metadata is loaded. Objects with no custom record types keep
// RecordTypeId null.
internal static class RecordTypeRuntime
{
    public static void AssignInsertDefaults(List<SObject> records)
    {
        if (records == null)
        {
            return;
        }

        foreach (var record in records)
        {
            AssignInsertDefault(record);
        }
    }

    public static void AssignInsertDefaultsForUpsert(List<SObject> records)
    {
        if (records == null)
        {
            return;
        }

        foreach (var record in records)
        {
            if (record?.Id == null)
            {
                AssignInsertDefault(record);
            }
        }
    }

    private static void AssignInsertDefault(SObject record)
    {
        if (record == null || !HasRecordTypeId(record) || !IsBlank(record.Peek("RecordTypeId")))
        {
            return;
        }

        var defaultId = RecordTypeCatalog.InsertDefaultId(record.ApiName);
        if (defaultId != null)
        {
            record.put("RecordTypeId", defaultId);
        }
    }

    private static bool HasRecordTypeId(SObject record) =>
        record.getSObjectType()?.getDescribe()?.fields?.getMap()?.get("RecordTypeId") != null;

    private static bool IsBlank(object value)
    {
        if (value == null)
        {
            return true;
        }

        return value is string text && string.IsNullOrWhiteSpace(text);
    }
}
