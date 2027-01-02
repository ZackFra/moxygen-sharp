namespace Apex.System;

internal static partial class MergeTriggers
{
    private static HashSet<ID> losers;

    internal static void DeleteLosers(SObject master, List<SObject> duplicates)
    {
        var (previous, outer) = (pending, losers);
        pending = (duplicates[0].Id, master.Id);
        losers = new HashSet<ID>(duplicates.Select(d => d.Id));
        try { Database.delete(duplicates); }
        finally { (pending, losers) = (previous, outer); }
    }

    internal static void ForgetMaster(SObject row)
    {
        if (row?.Id == null || row.ApiName is not ("Account" or "Contact" or "Lead")) return;
        if (row.GetStoredField("MasterRecordId") != null) row.DropField("MasterRecordId");
        if (CorpusApiRuntime.Stored(row.Id) is { } stored && stored.GetStoredField("MasterRecordId") != null) stored.DropField("MasterRecordId");
    }

    private static bool Loses(ID id) => pending is { } merge && (id.Equals(merge.Loser) || losers?.Contains(id) == true);
}

public partial class Database
{
    private static Action afterMergeDelete;
    private static int mergeDepth;

    // A merge runs one delete for every duplicate, moves their children without
    // firing triggers, and then updates the master once.
    private static List<MergeResult> MergeTogether(SObject master, List<SObject> duplicates, bool allOrNone)
    {
        if (duplicates.Count == 0 || !TriggerDispatcher.HasTriggers || duplicates.Any(d => d?.Id == null || ValidateMerge(master, d) != null))
            return MergeEach(master, duplicates, allOrNone);
        var savepoint = LocalDatabase.SetSavepointHandler?.Invoke();
        var related = new List<List<ID>>();
        var outer = afterMergeDelete;
        var deleting = true;
        try
        {
            foreach (var d in duplicates) DropSharedMemberships(master, d);
            mergeDepth = TriggerDispatcher.Depth;
            afterMergeDelete = () => { foreach (var d in duplicates) related.Add(ReparentMergeChildren(master, d, true)); };
            if (!TriggerDispatcher.DefersMergeDelete(duplicates)) RunAfterMergeDelete();
            MergeTriggers.DeleteLosers(master, new List<SObject>(duplicates));
            RunAfterMergeDelete();
            foreach (var d in duplicates) MarkMerged(master, d);
            deleting = false;
            StandardRecordDefaults.Lenient(() => update(master));
        }
        catch (DmlException e) when (e.HasDmlErrors)
        {
            if (savepoint != null) LocalDatabase.RollbackHandler?.Invoke(savepoint);
            var errors = new List<Error>(e.DmlErrors.Select(x => deleting ? Wide11BCompat.Error(StatusCode.DELETE_FAILED, x.Error.message) : x.Error));
            if (!allOrNone) return new List<MergeResult> { new() { success = false, errors = errors } };
            var id = master.Id.ToString();
            var failure = new DmlException(TriggerDispatcher.DmlMessage("merge", 0, id, errors[0]));
            foreach (var error in errors) failure.AddDmlError(0, id, error);
            throw failure;
        }
        finally { afterMergeDelete = outer; }
        return new List<MergeResult>(duplicates.Select((d, i) => new MergeResult
        {
            mergedId = master.Id,
            success = true,
            updatedRelatedIds = new List<string>(related[i].Select(x => x?.ToString())),
            mergedRecordIds = new List<string> { d.Id.ToString() }
        }));
    }

    internal static void RunAfterMergeDelete()
    {
        var move = afterMergeDelete;
        if (move == null || TriggerDispatcher.Depth != mergeDepth) return;
        afterMergeDelete = null;
        move?.Invoke();
    }

    private static void MoveChild(SObject patch, bool quiet)
    {
        if (quiet) UpdateActivities(new List<SObject> { patch }, true);
        else update(patch);
    }
}

public static partial class Limits
{
    // Triggers inside a merge see the single statement it costs.
    internal static T AsMergeDml<T>(Func<T> work)
    {
        if (folding || !TriggerDispatcher.HasTriggers) return AsOneDml(work);
        var (statements, rows) = (dmlStatements, dmlRows);
        recordDml(1);
        folding = true;
        folded = 0;
        try { return work(); }
        finally
        {
            folding = false;
            (dmlStatements, dmlRows) = (statements, rows);
            if (folded > 0) recordDml(1);
        }
    }
}

public static partial class TriggerDispatcher
{
    // Without delete triggers the rows go straight to storage, so children move first.
    internal static bool DefersMergeDelete(List<SObject> rows) => HasRelevant(rows, "delete") || HasRollupTriggers(rows);
}
