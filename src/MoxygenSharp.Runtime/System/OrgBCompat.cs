using System.Runtime.CompilerServices;

namespace Apex.System;

// Integrity rules for lookups, line items, events and users, observed on a live org.
internal static partial class StandardRecordDefaults
{
    private static int lenient;

    // Platform-generated writes keep their earlier, permissive behavior.
    internal static void Lenient(Action write)
    {
        lenient++;
        try { write(); }
        finally { lenient--; }
    }

    private static readonly Dictionary<string, (string Field, string Prefix, string Label)[]> Lookups = new()
    {
        ["Account"] = new[] { ("ParentId", "001", "Parent Account ID") },
        ["Contact"] = new[] { ("AccountId", "001", "Account ID"), ("ReportsToId", "003", "Reports To ID") },
        ["Opportunity"] = new[] { ("AccountId", "001", "Account ID") },
        ["Case"] = new[] { ("AccountId", "001", "Account ID"), ("ContactId", "003", "Contact ID") },
        ["Task"] = new[] { ("WhatId", (string)null, "Related To ID"), ("WhoId", null, "Name ID") },
        ["Event"] = new[] { ("WhatId", (string)null, "Related To ID"), ("WhoId", null, "Name ID") },
    };

    internal static bool Checked(SObject r) => lenient == 0 && CorpusApiRuntime.IsDeletedHandler != null &&
        r?.ApiName is "Account" or "Contact" or "Opportunity" or "Case" or "Task" or "Event" or "User" or "OpportunityLineItem";

    internal static Database.Error CheckOrgRules(SObject r, bool inserting)
    {
        if (!Checked(r)) return null;
        SObject prior = null;
        if (inserting) { if (r.Id != null) return null; }
        else if (r.Id == null || (prior = CorpusApiRuntime.Stored(r.Id)) == null) return null;

        var error = r.ApiName switch
        {
            "Event" when inserting => CheckEvent(r),
            "User" => CheckUser(r, inserting),
            "OpportunityLineItem" when inserting => CheckLine(r),
            _ => null,
        };
        error ??= TooLong(r);
        if (error != null || !Lookups.TryGetValue(r.ApiName, out var lookups)) return error;

        if (CheckLookups(r, prior, lookups, false) is { } broken) return broken;

        if (r.ApiName == "Account" && Changed(r, prior, "OwnerId") is { } owner && owner.to15().StartsWith("005") &&
            owner.to15() != SecurityRuntime.DefaultUserId.to15() && CorpusApiRuntime.Stored(owner) == null)
            return Err(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
        return null;
    }

    private static Database.Error CheckLookups(SObject r, SObject prior, (string Field, string Prefix, string Label)[] lookups, bool typeOnly)
    {
        foreach (var (field, expected, label) in lookups)
        {
            if (Changed(r, prior, field) is not { } id) continue;
            var full = id.to15();
            var prefix = full[..3];
            var wrong = field switch
            {
                "WhatId" => prefix is "003" or "00Q",
                "WhoId" => prefix is "001" or "006" or "500",
                _ => prefix != expected,
            };
            if (wrong) return Err(StatusCode.FIELD_INTEGRITY_EXCEPTION, label + ": id value of incorrect type: " + ID.valueOf(full), field);
            if (typeOnly) continue;
            if (expected == null && prefix is not ("001" or "003" or "006" or "500" or "00Q")) continue;
            if (CorpusApiRuntime.IsDeleted(id)) return Err(StatusCode.ENTITY_IS_DELETED, "entity is deleted");
            if (CorpusApiRuntime.Stored(id) != null) continue;
            return expected == null
                ? Err(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id")
                : Err(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, "insufficient access rights on cross-reference id: " + full);
        }

        return null;
    }

    private static ID Changed(SObject r, SObject prior, string field)
    {
        ID id;
        try { id = DataCompatRuntime.AsId(r.GetStoredField(field)); }
        catch (global::System.Exception) { return null; }
        if (id == null) return null;
        return prior != null && Is(prior.GetStoredField(field), id) ? null : id;
    }

    private static Database.Error Missing(string field) => Err(StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [" + field + "]", field);

    private static Database.Error CheckLine(SObject r)
    {
        var unit = r.GetStoredField("UnitPrice") != null;
        var total = r.GetStoredField("TotalPrice") != null;
        if (!unit && !total) return Err(StatusCode.FIELD_INTEGRITY_EXCEPTION, "field integrity exception: TotalPrice (total price must be specified)", "TotalPrice");
        if (unit && total) return Err(StatusCode.FIELD_INTEGRITY_EXCEPTION, "field integrity exception: UnitPrice (only one of unit price or total price may be specified)", "UnitPrice");
        return null;
    }

    private static Database.Error CheckEvent(SObject r)
    {
        if (GeneratedFieldAccess.Flag(r.GetStoredField("IsRecurrence")) == true || GeneratedFieldAccess.Flag(r.GetStoredField("IsRecurrence2")) == true) return null;
        var start = GeneratedFieldAccess.Stamp(r.GetStoredField("StartDateTime")) ?? GeneratedFieldAccess.Stamp(r.GetStoredField("ActivityDateTime"));
        var end = GeneratedFieldAccess.Stamp(r.GetStoredField("EndDateTime"));
        if (GeneratedFieldAccess.Flag(r.GetStoredField("IsAllDayEvent")) == true)
            return start == null && r.GetStoredField("ActivityDate") == null ? Missing("ActivityDate") : null;
        var minutes = GeneratedFieldAccess.Int(r.GetStoredField("DurationInMinutes"));
        if (minutes == null && end == null) return Missing("DurationInMinutes");
        if (start == null) return Missing("ActivityDateTime");
        if (end != null && end.getTime() < start.getTime()) return Err(StatusCode.FIELD_INTEGRITY_EXCEPTION, "Event duration cannot be negative", "EndDateTime");
        return null;
    }

    private static Database.Error CheckUser(SObject r, bool inserting)
    {
        if (inserting && MissingUserFields(r) is { } missing) return missing;
        return TooLong(r) ?? Wide7CCompat.CheckUser(r, inserting);
    }

    internal static void AfterOrgSave(SObject r, bool updating)
    {
        switch (r.ApiName)
        {
            case "User" when !updating:
                Flags(r, "ForecastEnabled", "ReceivesAdminInfoEmails", "UserPermissionsMarketingUser");
                Fill(r, "CommunityNickname", "User" + r.Id?.to15());
                Fill(r, "DigestFrequency", "D");
                break;
            case "OpportunityLineItem":
                foreach (var f in new[] { "UnitPrice", "TotalPrice", "ListPrice", "Quantity", "Subtotal" }) TwoPlaces(r, f);
                break;
            case "PricebookEntry":
                TwoPlaces(r, "UnitPrice");
                break;
        }
    }

    private static void TwoPlaces(SObject r, string f)
    {
        if (r.GetStoredField(f) is { } v and not string && GeneratedFieldAccess.Number(v) is { } n && n.Scale < 2) r.PutInternal(f, n + 0.00m);
    }
}

public partial class SObject
{
    public string getQuickActionName() => null;

    private static bool StrictObject(string type) => type is "Account" or "Contact" or "Lead" or "Opportunity" or "Case";

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void CheckUserPut(string name, object value, bool existed)
    {
        if (name == null || !StrictObject(ApiName) || name.Contains("__") || name.Contains('.') || name.Contains(' ')) return;
        if (existed || name.EndsWith("Address", StringComparison.OrdinalIgnoreCase)) return;
        var known = KnownFor();
        if (known != null && !known.Fields.Contains(name) && !known.Parents.Contains(name) && !known.Children.Contains(name) && CalledByUser())
            throw new SObjectException($"Invalid field {name} for {ApiName}");
    }
}

public static partial class Limits
{
    private static int testPhase;

    internal static void EnterTest()
    {
        if (testPhase != 0) throw new FinalException("Testing already started");
        if (TriggerDispatcher.InRecordTrigger) throw new FinalException("Cannot start testing while executing a trigger");
        testPhase = 1;
        Database.ForgetSavepoints();
        StartTest();
    }

    internal static void LeaveTest()
    {
        if (testPhase == 0) throw new FinalException("Testing has not started");
        if (testPhase == 2) throw new FinalException("Testing already stopped");
        if (TriggerDispatcher.InRecordTrigger) throw new FinalException("Cannot stop testing while executing a trigger");
        testPhase = 2;
        Database.ForgetSavepoints();
        StopTest();
    }
}

public partial class Database
{
    private static Database.Error NotInBin() => new() { statusCode = "UNDELETE_FAILED", message = "Entity is not in the recycle bin" };

    private static List<UndeleteResult> UndeleteRows(List<SObject> records, bool allOrNone)
    {
        List<UndeleteResult> results;
        try { results = TriggerDispatcher.Undelete(records, allOrNone, DataCompatRuntime.Undelete); }
        catch (DmlException e) when (e.Message == "Record does not exist" && records != null)
        {
            for (var i = 0; i < records.Count; i++)
                if (records[i]?.Id is { } id && !DataCompatRuntime.InRecycleBin(id)) throw TriggerDispatcher.DmlFailure("undelete", i, id.ToString(), NotInBin());
            throw;
        }
        if (results != null)
            foreach (var result in results)
                if (result is { success: false, errors: not null })
                    foreach (var e in result.errors)
                        if (e?.message == "Record does not exist") { e.statusCode = "UNDELETE_FAILED"; e.message = "Entity is not in the recycle bin"; }
        return results;
    }

    private static List<UpsertResult> UpsertRows(List<SObject> records, bool allOrNone)
    {
        if (records == null) return TriggerDispatcher.Upsert(records, allOrNone, UpsertActivities);
        if (records.Count > 1)
        {
            var seen = new HashSet<object>(global::System.Collections.Generic.ReferenceEqualityComparer.Instance);
            foreach (var r in records)
                if (r?.Id != null && !seen.Add(r)) throw new ListException("Before Insert or Upsert list must not have two identically equal elements");
        }
        var fresh = records.Select(r => r != null && r.Id == null).ToArray();
        List<UpsertResult> results;
        var missing = allOrNone || CorpusApiRuntime.IsDeletedHandler == null ? null : records.Select(r => r?.Id != null && UnknownRow(r)).ToArray();
        if (missing != null && missing.Contains(true))
        {
            var kept = new List<SObject>(records.Where((_, i) => !missing[i]));
            var saved = kept.Count == 0 ? new List<UpsertResult>() : DmlErrors.Run("Upsert", kept, () => TriggerDispatcher.Upsert(kept, false, UpsertActivities));
            results = new List<UpsertResult>();
            var cursor = 0;
            for (var i = 0; i < missing.Length; i++)
            {
                if (!missing[i]) { results.add(saved.get(cursor++)); continue; }
                var failed = new UpsertResult { success = false };
                failed.errors.add(MissingRow(records[i]));
                results.add(failed);
            }
        }
        else results = AtomicUpsert(records, allOrNone, () => DmlErrors.Run("Upsert", records, () => TriggerDispatcher.Upsert(records, allOrNone, UpsertActivities)));
        if (results != null && results.Count == fresh.Length)
            for (var i = 0; i < fresh.Length; i++)
                if (fresh[i] && results[i] is { success: false }) results[i].created = true;
        return allOrNone ? results : KeepFailedIds(records, results);
    }

    // Deleting the same id twice in one list succeeds for both positions.
    private static List<DeleteResult> DeleteDistinct(List<SObject> records, bool allOrNone, bool byId)
    {
        if (records != null)
            foreach (var r in records)
                if (r?.ApiName == "User") throw new TypeException("DML operation DELETE not allowed on User");
        if (!byId || records == null || records.Count < 2) return DmlErrors.Run("Delete", records, () => TriggerDispatcher.Delete(records, allOrNone, DataCompatRuntime.Delete));
        var first = new Dictionary<string, int>();
        var slot = new int[records.Count];
        var distinct = new List<SObject>();
        for (var i = 0; i < records.Count; i++)
        {
            var key = records[i]?.Id?.to15();
            if (key != null && first.TryGetValue(key, out var at)) { slot[i] = at; continue; }
            slot[i] = distinct.Count;
            if (key != null) first[key] = distinct.Count;
            distinct.add(records[i]);
        }
        if (distinct.Count == records.Count) distinct = records;
        var done = DmlErrors.Run("Delete", distinct, () => TriggerDispatcher.Delete(distinct, allOrNone, DataCompatRuntime.Delete));
        if (distinct == records || done == null || done.Count != distinct.Count) return done;
        return new List<DeleteResult>(slot.Select(i => done[i]));
    }

    private static List<SaveResult> InsertRows(List<SObject> records, bool allOrNone)
    {
        try { return TriggerDispatcher.Insert(records, allOrNone, InsertActivities); }
        catch (DmlException e) when (records != null && e.Message == "INVALID_FIELD_FOR_INSERT_UPDATE, cannot specify Id in an insert call: [Id]")
        {
            for (var i = 0; i < records.Count; i++)
            {
                if (records[i]?.Id is not { } id) continue;
                var error = new Error { statusCode = StatusCode.INVALID_FIELD_FOR_INSERT_UPDATE, message = "cannot specify Id in an insert call" };
                error.AddField("Id");
                throw TriggerDispatcher.DmlFailure("insert", i, id.ToString(), error);
            }
            throw;
        }
    }

    private static MergeResult UnknownMerge(SObject master, ID id, bool allOrNone)
    {
        if (master == null || id == null || allOrNone) return null;
        var result = new MergeResult { success = false };
        result.errors.add(new Error { statusCode = StatusCode.INVALID_CROSS_REFERENCE_KEY, message = "invalid cross reference id" });
        return result;
    }
}

public static partial class Security
{
    // Audit fields are never writable, even for unrestricted users.
}
