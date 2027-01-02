using System;
using System.Collections.Generic;

namespace Apex.System;

// Task and Event AccountId is a hidden calculated lookup. Shared Activities is
// not enabled, so the value comes from WhatId and WhoId rather than a junction.
// Client-supplied AccountId is ignored on DML, matching other non-createable
// calculated fields in this runtime: formula values can be assigned in memory,
// but reads and saves keep the calculated result.
internal static class ActivityAccountRuntime
{
    public static void Prepare(List<SObject> records)
    {
        if (records == null)
        {
            return;
        }

        foreach (var record in records)
        {
            if (IsActivity(record) && record.isSet("AccountId"))
            {
                record.PutInternal("AccountId", null);
            }
        }
    }

    public static void Apply(List<SObject> records, List<Database.SaveResult> results)
    {
        if (records == null)
        {
            return;
        }

        for (var index = 0; index < records.size(); index++)
        {
            var record = records.get(index);
            if (!IsActivity(record))
            {
                continue;
            }

            if (results != null && index < results.size() && results.get(index)?.isSuccess() != true)
            {
                continue;
            }

            Persist(record);
            StandardRecordDefaults.TouchActivity(CorpusApiRuntime.Stored(record.Id ?? (results != null && index < results.size() ? results.get(index)?.getId() : null)));
        }
    }

    public static void Apply(List<SObject> records)
    {
        Apply(records, null);
    }

    public static void ApplyQuery(List<SObject> rows)
    {
        if (rows == null)
        {
            return;
        }

        foreach (var row in rows)
        {
            if (!IsActivity(row))
            {
                continue;
            }

            var source = row.Id == null ? row : LocalDatabase.GetById(row.Id) ?? row;
            var accountId = Calculate(source);
            row.put("AccountId", accountId);
            if (source != null && source != row)
            {
                source.put("AccountId", accountId);
            }
        }
    }

    private static void Persist(SObject record)
    {
        if (record == null)
        {
            return;
        }

        var stored = record.Id == null ? null : LocalDatabase.GetById(record.Id);
        var source = stored ?? record;
        var accountId = Calculate(source);
        record.PutInternal("AccountId", accountId);
        stored?.put("AccountId", accountId);
    }

    internal static ID Calculate(SObject record)
    {
        if (!IsActivity(record))
        {
            return null;
        }

        var whatId = AsId(record.GetStoredField("WhatId") ?? record.Peek("WhatId"));
        if (whatId != null)
        {
            var what = LocalDatabase.GetById(whatId);
            if (TryAccountFromWhat(what, out var fromWhat))
            {
                return fromWhat;
            }
        }

        var whoId = AsId(record.GetStoredField("WhoId") ?? record.Peek("WhoId"));
        if (whoId == null)
        {
            return null;
        }

        var who = LocalDatabase.GetById(whoId);
        if (who != null && string.Equals(who.ApiName, "Contact", StringComparison.OrdinalIgnoreCase))
        {
            return AsId(who.GetStoredField("AccountId") ?? who.Peek("AccountId"));
        }

        return null;
    }

    // True means WhatId supplied the Account decision, even when the related
    // AccountId is blank. That keeps What precedence over Who.
    private static bool TryAccountFromWhat(SObject what, out ID accountId)
    {
        accountId = null;
        if (what == null)
        {
            return false;
        }

        if (string.Equals(what.ApiName, "Account", StringComparison.OrdinalIgnoreCase))
        {
            accountId = what.Id ?? AsId(what.GetStoredField("Id"));
            return true;
        }

        if (string.Equals(what.ApiName, "Opportunity", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(what.ApiName, "Contract", StringComparison.OrdinalIgnoreCase))
        {
            accountId = AsId(what.GetStoredField("AccountId") ?? what.Peek("AccountId"));
            return true;
        }

        return IsCustomObject(what.ApiName) && TryCustomAccountId(what, out accountId);
    }

    private static bool TryCustomAccountId(SObject record, out ID accountId)
    {
        accountId = null;
        var fields = record.getSObjectType()?.getDescribe()?.fields?.getMap();
        if (fields == null)
        {
            return false;
        }

        string chosen = null;
        foreach (var name in fields.keySet())
        {
            var describe = fields.get(name)?.getDescribe();
            if (describe?.getType() != DisplayType.REFERENCE || !ReferencesAccount(describe) || describe.isMasterDetail() != true)
            {
                continue;
            }

            if (string.Equals(describe.getName(), "AccountId", StringComparison.OrdinalIgnoreCase))
            {
                chosen = describe.getName();
                break;
            }

            if (string.Equals(describe.getRelationshipName(), "Account", StringComparison.OrdinalIgnoreCase))
            {
                chosen = describe.getName();
                break;
            }

            if (string.Equals(describe.getName(), "Account__c", StringComparison.OrdinalIgnoreCase))
            {
                chosen ??= describe.getName();
                continue;
            }

            chosen ??= describe.getName();
        }

        if (chosen == null)
        {
            return false;
        }

        accountId = AsId(record.GetStoredField(chosen) ?? record.Peek(chosen));
        return true;
    }

    private static bool ReferencesAccount(DescribeFieldResult describe)
    {
        var targets = describe.getReferenceTo();
        if (targets == null)
        {
            return false;
        }

        for (var index = 0; index < targets.size(); index++)
        {
            if (string.Equals(targets.get(index)?.ToString(), "Account", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsActivity(SObject record) =>
        record != null &&
        (string.Equals(record.ApiName, "Task", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(record.ApiName, "Event", StringComparison.OrdinalIgnoreCase));

    private static bool IsCustomObject(string apiName) =>
        !string.IsNullOrWhiteSpace(apiName) && apiName.EndsWith("__c", StringComparison.OrdinalIgnoreCase);

    private static ID AsId(object value)
    {
        if (value is ID id)
        {
            return id;
        }

        var text = Convert.ToString(value);
        return text != null && text.Length is 15 or 18 ? ID.valueOf(text) : null;
    }
}
