using System;

namespace Apex.System;

public static partial class Approval
{
    private static readonly HashSet<ID> LockedIds = new();

    public class LockResult
    {
        public bool success { get; set; }
        public ID id { get; set; }
        public List<Database.Error> errors { get; set; } = new();
        public bool isSuccess() => success;
        public ID getId() => success ? id : null;
        public List<Database.Error> getErrors() => errors ?? new List<Database.Error>();
    }

    public class UnlockResult
    {
        public bool success { get; set; }
        public ID id { get; set; }
        public List<Database.Error> errors { get; set; } = new();
        public bool isSuccess() => success;
        public ID getId() => success ? id : null;
        public List<Database.Error> getErrors() => errors ?? new List<Database.Error>();
    }

    public static bool isLocked(ID id)
    {
        Require(id);
        return LockedIds.Contains(id);
    }

    public static Map<ID, bool> isLocked(List<ID> ids)
    {
        if (ids == null) throw new TypeException("List is null");
        var statuses = new Map<ID, bool>();
        foreach (var id in ids)
        {
            if (id != null)
            {
                statuses.put(id, LockedIds.Contains(id));
            }
        }

        return statuses;
    }

    public static bool isLocked(SObject record)
    {
        if (record == null) throw new NullPointerException("Attempt to de-reference a null object");
        return LockedIds.Contains(RecordId(record, 0));
    }

    public static Map<ID, bool> isLocked(List<SObject> records)
    {
        Require(records);
        var statuses = new Map<ID, bool>();
        foreach (var record in records)
        {
            if (record?.Id != null)
            {
                statuses.put(record.Id, LockedIds.Contains(record.Id));
            }
        }

        return statuses;
    }

    public static LockResult @lock(ID recordId) => @lock(recordId, true);
    public static LockResult @lock(ID recordId, bool allOrNothing) =>
        ToLockResult(ChangeLocks(SingleId(recordId), allOrNothing, locking: true).get(0));

    public static List<LockResult> @lock(List<ID> recordIds) => @lock(recordIds, true);
    public static List<LockResult> @lock(List<ID> recordIds, bool allOrNothing)
    {
        var results = new List<LockResult>();
        foreach (var outcome in ChangeLocks(IdsFrom(recordIds), allOrNothing, locking: true))
        {
            results.add(ToLockResult(outcome));
        }

        return results;
    }

    public static LockResult @lock(SObject recordToLock) => @lock(recordToLock, true);
    public static LockResult @lock(SObject recordToLock, bool allOrNothing) =>
        ToLockResult(ChangeLocks(SingleRecord(recordToLock), allOrNothing, locking: true).get(0));

    public static List<LockResult> @lock(List<SObject> recordsToLock) => @lock(recordsToLock, true);
    public static List<LockResult> @lock(List<SObject> recordsToLock, bool allOrNothing)
    {
        var results = new List<LockResult>();
        foreach (var outcome in ChangeLocks(IdsFrom(recordsToLock), allOrNothing, locking: true))
        {
            results.add(ToLockResult(outcome));
        }

        return results;
    }

    public static List<LockResult> @lock(List<string> recordIds) => @lock(recordIds, true);
    public static List<LockResult> @lock(List<string> recordIds, bool allOrNothing) => @lock(TextIds(recordIds), allOrNothing);
    public static List<UnlockResult> unlock(List<string> recordIds) => unlock(recordIds, true);
    public static List<UnlockResult> unlock(List<string> recordIds, bool allOrNothing) => unlock(TextIds(recordIds), allOrNothing);

    private static List<ID> TextIds(List<string> recordIds)
    {
        Require(recordIds);
        var ids = new List<ID>();
        foreach (var id in recordIds) ids.add(id == null ? null : ID.valueOf(id));
        return ids;
    }

    public static UnlockResult unlock(ID recordId) => unlock(recordId, true);
    public static UnlockResult unlock(ID recordId, bool allOrNothing) =>
        ToUnlockResult(ChangeLocks(SingleId(recordId), allOrNothing, locking: false).get(0));

    public static List<UnlockResult> unlock(List<ID> recordIds) => unlock(recordIds, true);
    public static List<UnlockResult> unlock(List<ID> recordIds, bool allOrNothing)
    {
        var results = new List<UnlockResult>();
        foreach (var outcome in ChangeLocks(IdsFrom(recordIds), allOrNothing, locking: false))
        {
            results.add(ToUnlockResult(outcome));
        }

        return results;
    }

    public static UnlockResult unlock(SObject recordToUnlock) => unlock(recordToUnlock, true);
    public static UnlockResult unlock(SObject recordToUnlock, bool allOrNothing) =>
        ToUnlockResult(ChangeLocks(SingleRecord(recordToUnlock), allOrNothing, locking: false).get(0));

    public static List<UnlockResult> unlock(List<SObject> recordsToUnlock) => unlock(recordsToUnlock, true);
    public static List<UnlockResult> unlock(List<SObject> recordsToUnlock, bool allOrNothing)
    {
        var results = new List<UnlockResult>();
        foreach (var outcome in ChangeLocks(IdsFrom(recordsToUnlock), allOrNothing, locking: false))
        {
            results.add(ToUnlockResult(outcome));
        }

        return results;
    }

    public static void ResetLocks() => LockedIds.Clear();

    public static List<ID> SnapshotLocks() => new(LockedIds);

    public static void RestoreLocks(IEnumerable<ID> ids)
    {
        LockedIds.Clear();
        if (ids == null)
        {
            return;
        }

        foreach (var id in ids)
        {
            if (id != null)
            {
                LockedIds.Add(id);
            }
        }
    }

    private static List<Outcome> ChangeLocks(List<ID> ids, bool allOrNothing, bool locking)
    {
        Limits.recordDml(ids.size());
        var snapshot = SnapshotLocks();
        var results = new List<Outcome>();
        Outcome firstFailure = null;
        foreach (var id in ids)
        {
            var outcome = ChangeOne(id, locking);
            results.add(outcome);
            if (!outcome.Success && firstFailure == null)
            {
                firstFailure = outcome;
            }
        }

        if (firstFailure != null && allOrNothing)
        {
            RestoreLocks(snapshot);
            throw new DmlException(firstFailure.Errors.get(0).getMessage());
        }

        return results;
    }

    private static Outcome ChangeOne(ID id, bool locking)
    {
        if (id == null)
        {
            return Failure(null, "INVALID_ID_FIELD", "id is required");
        }

        if (FindRecord(id) == null)
        {
            return Failure(id, "INVALID_CROSS_REFERENCE_KEY", "invalid cross reference id: " + id);
        }

        if (locking)
        {
            LockedIds.Add(id);
        }
        else
        {
            LockedIds.Remove(id);
        }

        return new Outcome { Id = id, Success = true };
    }

    private static SObject FindRecord(ID id)
    {
        try
        {
            var record = LocalDatabase.GetById(id);
            return record == null || record.IsDeleted ? null : record;
        }
        catch (global::System.Exception)
        {
            // Moxygen DataStore.getById throws when that SObject type has no rows yet.
            return null;
        }
    }

    private static Outcome Failure(ID id, string statusCode, string message)
    {
        var errors = new List<Database.Error>();
        errors.add(new Database.Error { statusCode = statusCode, message = message });
        return new Outcome { Id = id, Success = false, Errors = errors };
    }

    private static LockResult ToLockResult(Outcome outcome) => new()
    {
        success = outcome.Success,
        id = outcome.Id,
        errors = outcome.Errors ?? new List<Database.Error>()
    };

    private static UnlockResult ToUnlockResult(Outcome outcome) => new()
    {
        success = outcome.Success,
        id = outcome.Id,
        errors = outcome.Errors ?? new List<Database.Error>()
    };

    private static List<ID> SingleId(ID id)
    {
        Require(id);
        var ids = new List<ID>();
        ids.add(id);
        return ids;
    }

    private static List<ID> SingleRecord(SObject record)
    {
        Require(record);
        var ids = new List<ID>();
        ids.add(RecordId(record, 0));
        return ids;
    }

    private static List<ID> IdsFrom(List<ID> recordIds)
    {
        Require(recordIds);
        return recordIds;
    }

    private static List<ID> IdsFrom(List<SObject> records)
    {
        Require(records);
        var ids = new List<ID>();
        foreach (var record in records)
        {
            ids.add(RecordId(record, ids.Count));
        }

        return ids;
    }

    private static void Require(object value)
    {
        if (value == null)
        {
            throw new NullPointerException("Argument 1 cannot be null");
        }
    }

    private sealed class Outcome
    {
        public ID Id { get; set; }
        public bool Success { get; set; }
        public List<Database.Error> Errors { get; set; } = new();
    }
}
