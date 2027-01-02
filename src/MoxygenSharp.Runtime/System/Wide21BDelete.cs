namespace Apex.System;

// Delete restrictions, cascades and undelete rules of standard records, observed on a live org.
public static partial class DataCompatRuntime
{
    private static readonly HashSet<string> FinalDeletes = new()
    {
        "CampaignMember", "ContentDocumentLink", "Group", "GroupMember", "OpportunityContactRole", "OpportunityLineItem", "OrderItem",
        "PricebookEntry", "UserRole", "FeedItem", "FeedComment", "Topic", "TopicAssignment",
    };

    private const string ActivatedOrder = "unable to modify activated order: cannot delete order, or add or remove order products";

    // Parent type -> (child type, lookup, wording). Wording without a leading '!' lists the children after "associated with the following".
    private static readonly Dictionary<string, (string Child, string Field, string Kind, string Label)[]> Restrictions = new()
    {
        ["Account"] = new[] { ("Entitlement", "AccountId", "entitlements", "Name"), ("Order", "AccountId", "active orders", "OrderNumber") },
        ["Contact"] = new[] { ("Case", "ContactId", "cases", "CaseNumber"), ("Contract", "CustomerSignedId", "contracts", "ContractNumber"), ("Order", "BillToContactId", "orders", "OrderNumber") },
        ["Asset"] = new[] { ("Case", "AssetId", "cases", "CaseNumber") },
        ["Product2"] = new[] { ("OpportunityLineItem", "Product2Id", "opportunity products", "OpportunityId.Name"), ("OrderItem", "Product2Id", "order products", "OrderItemNumber") },
        ["PricebookEntry"] = new[]
        {
            ("OpportunityLineItem", "PricebookEntryId", "!Products will not be deleted from opportunities. The archived record is still visible from these opportunity products: ", "OpportunityId.Name"),
            ("OrderItem", "PricebookEntryId", "!Products will not be deleted from orders. The archived record is still visible from these orders.: ", "OrderId.OrderNumber"),
        },
        ["Pricebook2"] = new[]
        {
            ("Opportunity", "Pricebook2Id", "opportunities", "Name"), ("OpportunityLineItem", "PricebookEntryId.Pricebook2Id", "opportunity products", "OpportunityId.Name"),
            ("Order", "Pricebook2Id", "orders", "OrderNumber"),
        },
    };

    private static object Along(SObject row, string path)
    {
        var dot = path.IndexOf('.');
        if (dot < 0) return row.GetStoredField(path);
        var next = Stored(AsId(row.GetStoredField(path[..dot])));
        return next?.GetStoredField(path[(dot + 1)..]);
    }

    private static bool Activated(SObject order) => Convert.ToString(order?.GetStoredField("StatusCode")) == "Activated";

    private static string Label(SObject row, string path) =>
        Convert.ToString(Along(row, path)) is { Length: > 0 } text ? text : Convert.ToString(Along(row, "OrderId.OrderNumber") ?? row.Id);

    private static Database.Error Restriction(SObject row, HashSet<ID> batch)
    {
        if (row.ApiName == "Order" && Activated(row) || row.ApiName == "OrderItem" && Activated(Stored(AsId(row.GetStoredField("OrderId")))))
            return Wide11BCompat.Error(StatusCode.DELETE_FAILED, ActivatedOrder);
        if (!Restrictions.TryGetValue(row.ApiName, out var rules)) return null;
        string message = null;
        foreach (var (child, field, kind, label) in rules)
        {
            var names = new List<string>();
            foreach (var c in CorpusApiRuntime.All(child))
            {
                if (batch.Contains(c.Id) || kind == "active orders" && !Activated(c)) continue;
                if (AsId(Along(c, field)) is not { } up || !up.Equals(row.Id)) continue;
                var name = Label(c, label);
                if (!names.Contains(name)) names.Add(name);
            }
            if (names.Count == 0) continue;
            message += (kind[0] == '!' ? kind[1..] : "Your attempt to delete " + Convert.ToString(row.GetStoredField("Name")) + " could not be completed because it is associated with the following " + kind + ".: ")
                + string.Join(", ", names) + " ";
            if (kind[0] == '!') break;
        }
        return message == null ? null : Wide11BCompat.Error(StatusCode.DELETE_FAILED, message);
    }

    private static List<Database.DeleteResult> DeleteRestricted(List<SObject> records, bool allOrNone)
    {
        List<Database.DeleteResult> Run(List<SObject> r) => Wide10CDelete.Delete(r, allOrNone, (x, a) => RelationshipDml.Delete(x, a, DeleteCascade));
        if (records == null || records.Count == 0 || StoreHandler == null || MergeTriggers.Merging || StandardRecordDefaults.LenientWrites) return Run(records);
        Database.DeleteResult[] preset = null;
        HashSet<ID> batch = null;
        for (var i = 0; i < records.Count; i++)
        {
            if (records[i] is not { Id: { } id, ApiName: { } type } || type is not ("Order" or "OrderItem") && !Restrictions.ContainsKey(type)) continue;
            if (Stored(id) is not { ApiName: not null } row || CorpusApiRuntime.IsDeleted(id)) continue;
            batch ??= new HashSet<ID>(records.Where(r => r?.Id != null).Select(r => r.Id));
            if (Restriction(row, batch) is not { } error) continue;
            if (allOrNone) throw TriggerDispatcher.DmlFailure("delete", i, id.ToString(), error);
            (preset ??= new Database.DeleteResult[records.Count])[i] = Wide11BCompat.Failed<Database.DeleteResult>(error, id);
        }
        return preset == null ? Run(records) : Wide11BCompat.Splice(records, preset, Run);
    }

    // An asset that has an account outlives its contact.
    private static bool Outlives(SObject row, string field) =>
        field == "ContactId" && row.ApiName == "Asset" && AsId(row.GetStoredField("AccountId")) != null;

    // Deleting a parent drops children that were deleted earlier from the recycle bin.
    private static void DropOrphans(IEnumerable<ID> gone)
    {
        HashSet<ID> removed = null;
        foreach (var table in StoreHandler())
        {
            if (!StandardCascade.TryGetValue(table.Key, out var fields)) continue;
            foreach (var row in table.Value)
            {
                if (row?.Id == null || !CorpusApiRuntime.IsDeleted(row.Id) || emptied.Contains(row.Id)) continue;
                removed ??= new HashSet<ID>(gone);
                if (removed.Contains(row.Id)) continue;
                foreach (var f in fields)
                    if (!Outlives(row, f) && AsId(row.GetStoredField(f)) is { } up && removed.Contains(up)) { emptied.Add(row.Id); break; }
            }
        }
    }

    private static IEnumerable<SObject> WithCascaded(IEnumerable<ID> roots)
    {
        foreach (var root in roots)
        {
            if (root == null) continue;
            if (Stored(root) is { } row) yield return row;
            if (cascaded.TryGetValue(root, out var kids)) foreach (var k in kids) if (Stored(k) is { } kid) yield return kid;
        }
    }

    private static List<Database.DeleteResult> DeleteWithEffects(List<SObject> records, bool allOrNone)
    {
        var results = DeleteRestricted(records, allOrNone);
        if (results == null || SetDeletedHandler == null) return results;
        var roots = results.Where(r => r != null && r.isSuccess() && r.getId() != null).Select(r => r.getId()).ToArray();
        if (roots.Length == 0) return results;
        var gone = WithCascaded(roots).ToArray();
        DropOrphans(gone.Select(g => g.Id));
        StandardRecordDefaults.AfterRemoval(gone);
        return results;
    }

    internal static Database.Error UndeleteRefusal(ID id) =>
        !StandardRecordDefaults.LenientWrites && SchemaCatalog.TypeFromId(id)?.ToString() is { } type && FinalDeletes.Contains(type) && CorpusApiRuntime.IsDeleted(id)
            ? Wide11BCompat.Error(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, "Entity type is not undeletable") : null;

    private static List<Database.UndeleteResult> UndeleteWithEffects(List<SObject> records, bool allOrNone)
    {
        var back = records == null || SetDeletedHandler == null ? null : WithCascaded(records.Select(r => r?.Id)).ToArray();
        var results = RelationshipDml.Undelete(UndeleteCascade(records, allOrNone));
        if (back is { Length: > 0 } && results != null && results.Any(r => r != null && r.isSuccess())) StandardRecordDefaults.AfterRemoval(back);
        return results;
    }
}

internal static partial class MergeTriggers
{
    internal static bool Merging => pending != null;
}

internal static partial class StandardRecordDefaults
{
    private static readonly string[] ActivityLinks = { "WhoId", "WhatId", "AccountId" };

    private static Date Counted(SObject a)
    {
        if (a?.ApiName is not ("Task" or "Event") || GeneratedFieldAccess.Day(a.GetStoredField("ActivityDate")) is not { } day) return null;
        return (a.ApiName == "Task" ? GeneratedFieldAccess.Flag(a.GetStoredField("IsClosed")) != true : day > Date.today()) ? null : day;
    }

    // Rollups and LastActivityDate follow deleted and restored records.
    internal static void AfterRemoval(SObject[] rows)
    {
        Refresh(Parents(rows.Where(r => r.ApiName == "CampaignMember")));
        HashSet<string> targets = null;
        foreach (var r in rows)
            if (Counted(r) != null)
                foreach (var f in ActivityLinks)
                    if (DataCompatRuntime.AsId(r.GetStoredField(f)) is { } t) (targets ??= new()).Add(t.to15());
        if (targets == null) return;
        var latest = new Dictionary<string, Date>();
        foreach (var a in CorpusApiRuntime.All("Task").Concat(CorpusApiRuntime.All("Event")))
        {
            if (Counted(a) is not { } day) continue;
            foreach (var f in ActivityLinks)
                if (DataCompatRuntime.AsId(a.GetStoredField(f))?.to15() is { } t && targets.Contains(t) && (!latest.TryGetValue(t, out var old) || day > old)) latest[t] = day;
        }
        foreach (var t in targets)
            if (CorpusApiRuntime.Stored(ID.valueOf(t)) is { } target && !CorpusApiRuntime.IsDeleted(target.Id)) Put(target, "LastActivityDate", latest.GetValueOrDefault(t));
    }
}
