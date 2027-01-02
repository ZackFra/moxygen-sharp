using System.Globalization;

namespace Apex.System;

public static partial class Wide8ACompat
{
    static Wide8ACompat()
    {
        StandardClears["Account"] = new[] { "ParentId" };
        StandardClears["Contact"] = new[] { "ReportsToId" };
        StandardClears["Case"] = new[] { "ParentId" };
        StandardClears["Campaign"] = new[] { "ParentId" };
        StandardClears["Opportunity"] = new[] { "CampaignId", "ContractId" };
        StandardClears["Asset"] = new[] { "Product2Id", "ParentId", "ContactId" };
        StandardClears["Order"] = new[] { "OpportunityId" };
    }
}

internal static partial class StandardRecordDefaults
{
    // A status the campaign does not define falls back to the campaign's default.
    private static void KnownMemberStatus(SObject r, ID campaign, SObject[] statuses)
    {
        var status = Str(r, "Status");
        if (campaign == null || string.IsNullOrEmpty(status) || lenient > 0) return;
        if (SoqlCompat.Same(status, "Sent") || SoqlCompat.Same(status, "Responded")) return;
        if (statuses.Any(s => SoqlCompat.Same(Str(s, "Label"), status))) return;
        if (StandardValueSets.DeclaredEntry("CampaignMember", "Status", status) != null) return;
        if (CorpusApiRuntime.Stored(campaign) == null) return;
        r.DropField("Status");
    }
}

public static partial class DataCompatRuntime
{
    // A record removed by a cascade comes back only with its parent.
    internal static bool WasCascaded(ID id) =>
        id != null && cascaded.Count > 0 && cascaded.Values.Any(children => children.Contains(id)) && CorpusApiRuntime.IsDeleted(id);

    internal static bool CascadesFrom(ID child, HashSet<ID> earlier)
    {
        var seen = new HashSet<ID> { child };
        var queue = new Queue<ID>();
        queue.Enqueue(child);
        while (queue.Count > 0)
        {
            var row = Stored(queue.Dequeue());
            if (row?.ApiName == null || !StandardCascade.TryGetValue(row.ApiName, out var fields)) continue;
            foreach (var f in fields)
            {
                ID parent;
                try { parent = AsId(row.GetStoredField(f)); } catch (global::System.Exception) { continue; }
                if (parent == null || Outlives(row, f) || !seen.Add(parent)) continue;
                if (earlier.Contains(parent)) return true;
                queue.Enqueue(parent);
            }
        }
        return false;
    }
}

internal static class Wide11BCompat
{
    internal static Database.Error Error(string code, string message, string field = null)
    {
        var e = new Database.Error { statusCode = code, message = message };
        if (field != null) e.AddField(field);
        return e;
    }

    internal static T Failed<T>(Database.Error error, ID id = null) where T : Database.SaveResult, new()
    {
        var r = new T { success = false, id = id?.ToString() };
        r.errors.add(error);
        return r;
    }

    // Runs the rows without a preset result and puts every result back in its place.
    internal static List<T> Splice<T>(List<SObject> records, T[] preset, Func<List<SObject>, List<T>> run) where T : Database.SaveResult
    {
        var kept = new List<SObject>(records.Where((_, i) => preset[i] == null));
        var done = kept.Count == 0 ? new List<T>() : run(kept);
        if (done == null || done.Count != kept.Count) return done;
        var cursor = 0;
        return new List<T>(preset.Select(p => p ?? done[cursor++]));
    }
}

public partial class Database
{
    // ---------- GroupMember ----------

    private static string MemberKey(SObject r)
    {
        if (r?.ApiName != "GroupMember") return null;
        try
        {
            return DataCompatRuntime.AsId(r.GetStoredField("GroupId")) is { } g && DataCompatRuntime.AsId(r.GetStoredField("UserOrGroupId")) is { } u ? g.to15() + u.to15() : null;
        }
        catch (global::System.Exception) { return null; }
    }

    // Adding an existing member to a group succeeds with the existing membership.
    private static List<SaveResult> InsertMembers(List<SObject> records, bool allOrNone)
    {
        if (records == null || records.Count == 0 || records[0]?.ApiName != "GroupMember" || CorpusApiRuntime.IsDeletedHandler == null
            || records.Any(r => r?.ApiName != "GroupMember" || r.Id != null)) return InsertRows(records, allOrNone);
        var existing = new Dictionary<string, ID>();
        foreach (var m in CorpusApiRuntime.All("GroupMember")) if (MemberKey(m) is { } k) existing.TryAdd(k, m.Id);
        var preset = new SaveResult[records.Count];
        var first = new Dictionary<string, int>();
        var repeat = new int[records.Count];
        var any = false;
        for (var i = 0; i < records.Count; i++)
        {
            repeat[i] = -1;
            if (MemberKey(records[i]) is not { } k) continue;
            if (existing.TryGetValue(k, out var id))
            {
                records[i].Id = id;
                preset[i] = new SaveResult { success = true, id = id.ToString() };
                any = true;
            }
            else if (first.TryGetValue(k, out var at))
            {
                if (ReferenceEquals(records[at], records[i])) return InsertRows(records, allOrNone);
                repeat[i] = at;
                preset[i] = new SaveResult();
                any = true;
            }
            else first[k] = i;
        }
        if (!any) return InsertRows(records, allOrNone);
        var results = Wide11BCompat.Splice(records, preset, kept => InsertRows(kept, allOrNone));
        if (results == null || results.Count != records.Count) return results;
        for (var i = 0; i < records.Count; i++)
        {
            if (repeat[i] < 0) continue;
            results[i] = results[repeat[i]];
            if (results[i]?.success == true) records[i].Id = results[i].getId();
        }
        return results;
    }

    // ---------- Delete and undelete ----------

    // A child listed after the parent that cascades to it is already deleted.
    private static List<DeleteResult> DeleteOrdered(List<SObject> records, bool allOrNone, bool byId)
    {
        if (records == null || records.Count < 2 || CorpusApiRuntime.IsDeletedHandler == null) return DeleteDistinct(records, allOrNone, byId);
        var earlier = new HashSet<ID>();
        DeleteResult[] preset = null;
        for (var i = 0; i < records.Count; i++)
        {
            if (records[i]?.Id is not { } id || earlier.Contains(id)) continue;
            if (earlier.Count > 0 && !CorpusApiRuntime.IsDeleted(id) && DataCompatRuntime.CascadesFrom(id, earlier))
            {
                var error = Wide11BCompat.Error(StatusCode.ENTITY_IS_DELETED, "entity is deleted");
                if (allOrNone) throw TriggerDispatcher.DmlFailure("delete", i, id.ToString(), error);
                (preset ??= new DeleteResult[records.Count])[i] = Wide11BCompat.Failed<DeleteResult>(error, id);
                continue;
            }
            earlier.Add(id);
        }
        return preset == null ? DeleteDistinct(records, allOrNone, byId) : Wide11BCompat.Splice(records, preset, kept => DeleteDistinct(kept, false, byId));
    }

    private static List<UndeleteResult> UndeleteChecked(List<SObject> records, bool allOrNone)
    {
        if (records == null || records.Count == 0 || CorpusApiRuntime.IsDeletedHandler == null) return UndeleteRows(records, allOrNone);
        var restored = UndeleteDistinct(records, allOrNone);
        if (restored != null)
            foreach (var r in restored)
                if (r is { success: true } && CorpusApiRuntime.Stored(r.getId()) is { } row && row.GetStoredField("MasterRecordId") != null) row.DropField("MasterRecordId");
        return restored;
    }

    private static List<UndeleteResult> UndeleteDistinct(List<SObject> records, bool allOrNone)
    {
        UndeleteResult[] preset = null;
        var first = new Dictionary<ID, int>();
        var repeat = new Dictionary<int, int>();
        var restored = new FieldConstraints.Batch();
        for (var i = 0; i < records.Count; i++)
        {
            if (records[i]?.Id is not { } id) continue;
            if (first.TryGetValue(id, out var at))
            {
                repeat[i] = at;
                (preset ??= new UndeleteResult[records.Count])[i] = new UndeleteResult();
                continue;
            }
            first[id] = i;
            var refusal = DataCompatRuntime.UndeleteRefusal(id) ?? (DataCompatRuntime.WasCascaded(id) ? NotInBin() : null) ?? restored.W24BRestore(id);
            if (refusal == null) continue;
            if (allOrNone) throw TriggerDispatcher.DmlFailure("undelete", i, id.ToString(), refusal);
            (preset ??= new UndeleteResult[records.Count])[i] = Wide11BCompat.Failed<UndeleteResult>(refusal, id);
        }
        if (preset == null) return UndeleteRows(records, allOrNone);
        var results = Wide11BCompat.Splice(records, preset, kept => UndeleteRows(kept, allOrNone));
        if (results != null && results.Count == records.Count) foreach (var (i, at) in repeat) results[i] = results[at];
        return results;
    }

    // ---------- Upsert by external id ----------

    private static List<UpsertResult> UpsertByKey(List<SObject> records, string field, bool allOrNone)
    {
        if (records == null || records.Count == 0 || LocalDatabase.QueryHandler == null || CorpusApiRuntime.IsDeletedHandler == null) return null;
        var type = records[0]?.ApiName;
        if (type == null || records.Any(r => r == null || r.ApiName != type)) return null;
        var describe = SoqlCompat.Field(type, field);
        if (describe == null || !(describe.isExternalID() || describe.isIdLookup() || describe.Metadata != null && describe.isAutoNumber())) return null;
        field = describe.getName();

        var keys = new string[records.Count];
        var shown = new Dictionary<string, string>();
        var counts = new Dictionary<string, int>();
        var errors = new Error[records.Count];
        var given = new ID[records.Count];
        var ignoreCase = !describe.isCaseSensitive() && describe.getType() != DisplayType.ID;
        for (var i = 0; i < records.Count; i++)
        {
            var r = records[i];
            var value = Wide23BDml.UpsertValue(describe, ApexBoxing.Unbox(r.Peek(field)));
            if (value == null || value is string blank && string.IsNullOrWhiteSpace(blank))
            {
                errors[i] = Wide11BCompat.Error(StatusCode.MISSING_ARGUMENT, field + " not specified");
                continue;
            }
            var text = Convert.ToString(value, CultureInfo.InvariantCulture);
            var key = ignoreCase ? text.ToLowerInvariant() : text;
            if (r.Id != null) given[i] = r.Id; else keys[i] = key;
            shown.TryAdd(key, text);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        var matches = new ID[records.Count];
        for (var i = 0; i < records.Count; i++)
        {
            if (errors[i] == null && given[i] != null)
            {
                var value = ApexBoxing.Unbox(records[i].Peek(field));
                var text = Convert.ToString(value, CultureInfo.InvariantCulture);
                var held = ignoreCase ? text.ToLowerInvariant() : text;
                if (counts[held] > 1) errors[i] = Wide11BCompat.Error(StatusCode.DUPLICATE_VALUE, "Duplicate external id specified: " + shown[held], field);
                else if (Wide22BDml.UnmatchedKey(records[i], field, value)) errors[i] = Wide11BCompat.Error(StatusCode.INVALID_FIELD_FOR_INSERT_UPDATE, "cannot specify Id in an insert call", "Id");
                if (counts[held] > 1) given[i] = null;
            }
            if (errors[i] == null && keys[i] is { } key)
            {
                if (counts[key] > 1) errors[i] = Wide11BCompat.Error(StatusCode.DUPLICATE_VALUE, "Duplicate external id specified: " + shown[key], field);
                else
                {
                    var literal = Convert.ToString(records[i].Peek(field), CultureInfo.InvariantCulture).Replace("'", "\\'");
                    var found = LocalDatabase.QueryHandler("SELECT Id FROM " + type + " WHERE " + field + " = '" + literal + "'", new Map<string, object>());
                    found = Wide24BDml.Exact(describe, type, field, ApexBoxing.Unbox(records[i].Peek(field)), literal, found);
                    if (found != null && found.size() > 1)
                        errors[i] = Wide11BCompat.Error(StatusCode.DUPLICATE_EXTERNAL_ID, (SoqlCompat.Field(type, field)?.getLabel() ?? field) + ": more than one record found for external id field: [" + string.Join(", ", found.Select(f => f.Id.ToString())) + "]", field);
                    else if (found != null && found.size() == 1) matches[i] = found.get(0).Id;
                }
            }
            if (errors[i] != null && allOrNone) throw TriggerDispatcher.DmlFailure("upsert", i, records[i].Id?.ToString(), errors[i]);
        }
        for (var i = 0; i < records.Count; i++) if (matches[i] != null) records[i].Id = matches[i];
        if (errors.All(e => e == null)) return Wide22BDml.Matched(records, matches, () => upsert(records, allOrNone));
        var failed = errors.Count(e => e != null);
        if (failed == records.Count) Limits.recordDml(records.Count); else Limits.AddDmlRows(failed);
        return Wide22BDml.Matched(records, matches, () => Wide11BCompat.Splice(records, errors.Select((e, i) => e == null ? null : new UpsertResult { success = false, created = given[i] != null, errors = new List<Error> { e } }).ToArray(), kept => upsert(kept, false)));
    }

    // ---------- Merge ----------

    private static List<MergeResult> MergeChecked(SObject master, List<SObject> duplicates, bool allOrNone)
    {
        if (master?.Id == null || duplicates == null || CorpusApiRuntime.IsDeletedHandler == null) return MergeEach(master, duplicates, allOrNone);
        List<MergeResult> Fail(Error e, ID on = null)
        {
            if (allOrNone) throw TriggerDispatcher.DmlFailure("merge", 0, (on ?? master.Id).ToString(), e);
            return new List<MergeResult> { FailedMerge(e.message, e.statusCode) };
        }
        var seen = new HashSet<ID>();
        foreach (var d in duplicates)
            if (d?.Id != null && !seen.Add(d.Id)) throw new ListException("Duplicate id in list: " + d.Id);
        if (duplicates.Count > 2)
            return Fail(Wide11BCompat.Error(StatusCode.LIMIT_EXCEEDED, $"A single merge request cannot involve more than 3 records, including the master record, had {duplicates.Count} for master record {master.Id}"));
        foreach (var d in duplicates)
        {
            if (d?.Id == null || ValidateMerge(master, d) != null) continue;
            if (CorpusApiRuntime.IsDeleted(d.Id)) return Fail(Wide11BCompat.Error(StatusCode.ENTITY_IS_DELETED, "entity is deleted"), d.Id);
            var up = master.ApiName switch { "Account" => "ParentId", "Contact" => "ReportsToId", _ => null };
            if (up == null) continue;
            var at = master.isSet(up) ? master : CorpusApiRuntime.Stored(master.Id);
            for (var hops = 0; at != null && hops < 100; hops++)
            {
                if (DataCompatRuntime.AsId(at.GetStoredField(up)) is not { } parent) break;
                if (parent.Equals(d.Id)) return Fail(Wide11BCompat.Error(StatusCode.CIRCULAR_DEPENDENCY, "Records being merged into the principal are ancestors of the master."));
                at = CorpusApiRuntime.Stored(parent);
            }
        }
        return MergeTogether(master, duplicates, allOrNone);
    }

    // The master keeps its own membership when both records belong to one campaign.
    private static void DropSharedMemberships(SObject master, SObject duplicate)
    {
        var link = master.ApiName switch { "Contact" => "ContactId", "Lead" => "LeadId", _ => null };
        if (link == null || master.Id == null || duplicate.Id == null || DataCompatRuntime.SetDeletedHandler == null) return;
        var members = CorpusApiRuntime.All("CampaignMember").ToArray();
        if (members.Length == 0) return;
        var mine = members.Where(m => master.Id.Equals(DataCompatRuntime.AsId(m.GetStoredField(link)))).Select(m => DataCompatRuntime.AsId(m.GetStoredField("CampaignId"))).ToHashSet();
        foreach (var m in members)
            if (duplicate.Id.Equals(DataCompatRuntime.AsId(m.GetStoredField(link))) && mine.Contains(DataCompatRuntime.AsId(m.GetStoredField("CampaignId"))))
                DataCompatRuntime.SetDeletedHandler(m, true);
    }

    private static void MarkMerged(SObject master, SObject duplicate)
    {
        if (master.Id != null && duplicate.ApiName is "Account" or "Contact" or "Lead" && CorpusApiRuntime.Stored(duplicate.Id) is { } loser)
            loser.PutInternal("MasterRecordId", master.Id);
    }
}
