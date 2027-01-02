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

public static partial class TriggerDispatcher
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
        StateCountryPicklists.PrepareInsert(records);
        return SharingRuntime.Wide17DDml(records, allOrNone, "insert", (r, a) => PublishDocuments(r, Execute(r, a, "insert", handler), a));
    }

    public static List<Database.SaveResult> Update(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.SaveResult>> handler)
    {
        return SharingRuntime.Wide17DDml(records, allOrNone, "update", (r, a) => Execute(r, a, "update", handler));
    }

    public static List<Database.UpsertResult> Upsert(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.UpsertResult>> handler)
    {
        RecordTypeRuntime.AssignInsertDefaultsForUpsert(records);
        FieldConstraints.ApplyDefaults(records);
        StateCountryPicklists.PrepareInsert(records);
        return SharingRuntime.Wide17DDml(records, allOrNone, "upsert", (r, a) => Execute(r, a, "upsert", handler));
    }

    public static List<Database.DeleteResult> Delete(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.DeleteResult>> handler) =>
        SharingRuntime.Wide17DDml(records, allOrNone, "delete", (r, a) => Execute(r, a, "delete", handler));

    public static List<Database.UndeleteResult> Undelete(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.UndeleteResult>> handler) =>
        SharingRuntime.Dml(records, allOrNone, "undelete", (r, a) => Execute(r, a, "undelete", handler));

    private static bool HasRelevant(List<SObject> records, string operation)
    {
        if (FlowRuntime.HasTriggers(records, operation) || ApprovalRuntime.HasWorkflow(records, operation)) return true;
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
