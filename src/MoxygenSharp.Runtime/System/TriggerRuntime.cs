using System;
using System.Collections.Generic;
using System.Linq;

namespace Apex.System;

public sealed class TriggerRegistration
{
    public string Name { get; init; }
    public string SObjectName { get; init; }
    public HashSet<string> Events { get; init; }
    public Action Body { get; init; }
}

public static class TriggerDispatcher
{
    private static readonly List<TriggerRegistration> Registrations = new();
    private static readonly Stack<TriggerFrame> Frames = new();
    private const int MaxDepth = 16;

    public static bool HasTriggers => Registrations.Count > 0;

    public static bool IsRegisteredTrigger(string name) =>
        !string.IsNullOrWhiteSpace(name) && Registrations.Any(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<TriggerRegistration> RegisteredTriggers => Registrations;

    public static TriggerFrame Current => Frames.Count == 0 ? null : Frames.Peek();

    public static void ClearRegistrations() => Registrations.Clear();

    public static void ResetContext()
    {
        Frames.Clear();
        FieldConstraints.ResetAutoNumbers();
    }

    public static void Register(string name, string sobjectName, IEnumerable<string> events, Action body)
    {
        Registrations.RemoveAll(existing => string.Equals(existing.Name, name, StringComparison.OrdinalIgnoreCase));
        Registrations.Add(new TriggerRegistration
        {
            Name = name,
            SObjectName = sobjectName,
            Events = new HashSet<string>(events.Select(NormalizeEvent), StringComparer.OrdinalIgnoreCase),
            Body = body
        });
    }

    public static List<Database.SaveResult> Insert(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.SaveResult>> handler)
    {
        RecordTypeRuntime.AssignInsertDefaults(records);
        FieldConstraints.ApplyDefaults(records);
        return RunSave(records, allOrNone, "insert", handler, beforeNeedsOld: false, afterUsesNew: true);
    }

    public static List<Database.SaveResult> Update(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.SaveResult>> handler)
    {
        return RunSave(records, allOrNone, "update", handler, beforeNeedsOld: true, afterUsesNew: true);
    }

    public static List<Database.UpsertResult> Upsert(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.UpsertResult>> handler)
    {
        RecordTypeRuntime.AssignInsertDefaultsForUpsert(records);
        FieldConstraints.ApplyDefaults(records);
        var validation = ValidationRuleRuntime.HasRules(records) ? new ValidationRuleRuntime.Batch(records, "upsert") : null;
        if (validation != null)
        {
            var save = handler;
            handler = (batch, flag) => validation.Save(batch, flag, save);
        }

        if (records == null || !HasRelevant(records, "insert") && !HasRelevant(records, "update"))
        {
            return handler(records, allOrNone);
        }

        var inserts = new List<SObject>();
        var updates = new List<SObject>();
        foreach (var record in records)
        {
            if (record?.Id == null)
            {
                inserts.add(record);
            }
            else
            {
                updates.add(record);
            }
        }

        var savepoint = LocalDatabase.SetSavepointHandler?.Invoke();
        try
        {
            Fire(inserts, "before", "insert", oldRecords: null);
            Fire(updates, "before", "update", SnapshotOld(updates));
            ThrowIfErrors(records, allOrNone);
            var results = handler(records, allOrNone);
            if (validation != null)
            {
                inserts = validation.AcceptedSubset(inserts);
                updates = validation.AcceptedSubset(updates);
            }

            Fire(inserts, "after", "insert", oldRecords: null);
            Fire(updates, "after", "update", FlowRuntime.UpsertPrior(updates) ?? SnapshotOld(updates));
            if (HasErrors(records))
            {
                Rollback(savepoint);
                ThrowIfErrors(records, true);
            }

            return results;
        }
        catch
        {
            Rollback(savepoint);
            throw;
        }
    }

    public static List<Database.DeleteResult> Delete(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.DeleteResult>> handler)
    {
        if (records == null || !HasRelevant(records, "delete"))
        {
            return handler(records, allOrNone);
        }

        var oldRecords = SnapshotOld(records);
        var savepoint = LocalDatabase.SetSavepointHandler?.Invoke();
        try
        {
            Fire(records, "before", "delete", oldRecords);
            ThrowIfErrors(records, allOrNone);
            var results = handler(records, allOrNone);
            Fire(records, "after", "delete", oldRecords);
            if (HasErrors(records))
            {
                Rollback(savepoint);
                ThrowIfErrors(records, true);
            }

            return results;
        }
        catch
        {
            Rollback(savepoint);
            throw;
        }
    }

    public static List<Database.UndeleteResult> Undelete(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.UndeleteResult>> handler)
    {
        if (records == null || !HasRelevant(records, "undelete"))
        {
            return handler(records, allOrNone);
        }

        var results = handler(records, allOrNone);
        Fire(records, "after", "undelete", oldRecords: null);
        ThrowIfErrors(records, allOrNone);
        return results;
    }

    private static List<Database.SaveResult> RunSave(
        List<SObject> records,
        bool allOrNone,
        string operation,
        Func<List<SObject>, bool, List<Database.SaveResult>> handler,
        bool beforeNeedsOld,
        bool afterUsesNew)
    {
        var validation = ValidationRuleRuntime.HasRules(records) ? new ValidationRuleRuntime.Batch(records, operation) : null;
        if (validation != null)
        {
            var save = handler;
            handler = (batch, flag) => validation.Save(batch, flag, save);
        }

        if (records == null || !HasRelevant(records, operation))
        {
            return handler(records, allOrNone);
        }

        var oldRecords = beforeNeedsOld ? SnapshotOld(records) : null;
        var savepoint = LocalDatabase.SetSavepointHandler?.Invoke();
        try
        {
            Fire(records, "before", operation, oldRecords);
            ThrowIfErrors(records, allOrNone);
            var results = handler(records, allOrNone);
            if (validation != null)
            {
                Fire(validation.Accepted(records), "after", operation, validation.Accepted(oldRecords));
            }
            else
            {
                Fire(afterUsesNew ? records : records, "after", operation, oldRecords);
            }
            if (HasErrors(records))
            {
                Rollback(savepoint);
                ThrowIfErrors(records, true);
            }

            return results;
        }
        catch
        {
            Rollback(savepoint);
            throw;
        }
    }

    private static void Fire(List<SObject> records, string timing, string operation, List<SObject> oldRecords)
    {
        if (records == null || records.size() == 0)
        {
            return;
        }

        if (timing == "before") FlowRuntime.Fire(records, timing, operation, oldRecords);
        foreach (var group in records.Where(record => record != null).GroupBy(record => record.ApiName, StringComparer.OrdinalIgnoreCase))
        {
            var eventName = timing + " " + operation;
            var matches = Registrations.Where(registration =>
                string.Equals(registration.SObjectName, group.Key, StringComparison.OrdinalIgnoreCase) &&
                registration.Events.Contains(eventName)).ToList();
            if (matches.Count == 0)
            {
                continue;
            }

            if (Frames.Count >= MaxDepth)
            {
                throw new DmlException("Maximum trigger depth exceeded");
            }

            var current = group.ToList();
            var news = new List<SObject>();
            var olds = new List<SObject>();
            for (var i = 0; i < records.size(); i++)
            {
                var record = records.get(i);
                if (record == null || !string.Equals(record.ApiName, group.Key, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (operation != "delete")
                {
                    news.add(record);
                }

                if (oldRecords != null && i < oldRecords.size())
                {
                    olds.add(oldRecords.get(i));
                }
                else if (operation == "delete" || operation == "undelete")
                {
                    olds.add(record);
                }
            }

            var frame = new TriggerFrame
            {
                IsBefore = timing == "before",
                IsAfter = timing == "after",
                IsInsert = operation == "insert",
                IsUpdate = operation == "update",
                IsDelete = operation == "delete",
                IsUndelete = operation == "undelete",
                NewRecords = operation == "delete" ? null : news,
                OldRecords = operation == "insert" ? null : olds,
                NewMap = BuildMap(operation == "delete" || (operation == "insert" && timing == "before") ? null : news),
                OldMap = BuildMap(operation == "insert" ? null : olds)
            };

            Frames.Push(frame);
            try
            {
                foreach (var match in matches)
                {
                    match.Body();
                }
            }
            finally
            {
                Frames.Pop();
            }
        }
        if (timing == "after") FlowRuntime.Fire(records, timing, operation, oldRecords);
    }

    private static List<SObject> SnapshotOld(List<SObject> records)
    {
        var snapshot = new List<SObject>();
        if (records == null)
        {
            return snapshot;
        }

        foreach (var record in records)
        {
            if (record?.Id == null)
            {
                snapshot.add(record?.clone(true, true, true, false));
                continue;
            }

            var stored = LocalDatabase.GetById(record.Id);
            snapshot.add(stored == null ? record.clone(true, true, true, false) : stored.clone(true, true, true, false));
        }

        return snapshot;
    }

    private static Map<ID, SObject> BuildMap(List<SObject> records)
    {
        if (records == null)
        {
            return null;
        }

        var map = new Map<ID, SObject>();
        foreach (var record in records)
        {
            if (record?.Id != null)
            {
                map.put(record.Id, record);
            }
        }

        return map;
    }

    private static bool HasRelevant(List<SObject> records, string operation)
    {
        if (FlowRuntime.HasTriggers(records, operation)) return true;
        if (!HasTriggers || records == null)
        {
            return false;
        }

        foreach (var record in records)
        {
            if (record == null)
            {
                continue;
            }

            foreach (var registration in Registrations)
            {
                if (!string.Equals(registration.SObjectName, record.ApiName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (registration.Events.Any(eventName => eventName.EndsWith(operation, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasErrors(List<SObject> records)
    {
        return records != null && records.Any(record => record != null && record.hasErrors());
    }

    private static void ThrowIfErrors(List<SObject> records, bool allOrNone)
    {
        if (!allOrNone || !HasErrors(records))
        {
            return;
        }

        var message = records.Where(record => record != null && record.hasErrors())
            .SelectMany(record => record.getErrors())
            .FirstOrDefault() ?? "Trigger rejected the record";
        throw new DmlException(message);
    }

    private static void Rollback(Savepoint savepoint)
    {
        if (savepoint != null)
        {
            LocalDatabase.RollbackHandler?.Invoke(savepoint);
        }
    }

    private static string NormalizeEvent(string value) =>
        string.Join(" ", (value ?? string.Empty).Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
}

public sealed class TriggerFrame
{
    public bool IsBefore { get; init; }
    public bool IsAfter { get; init; }
    public bool IsInsert { get; init; }
    public bool IsUpdate { get; init; }
    public bool IsDelete { get; init; }
    public bool IsUndelete { get; init; }
    public List<SObject> NewRecords { get; init; }
    public List<SObject> OldRecords { get; init; }
    public Map<ID, SObject> NewMap { get; init; }
    public Map<ID, SObject> OldMap { get; init; }
}
