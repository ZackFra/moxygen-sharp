namespace Apex.System;

public partial class SObjectAccessDecision
{
    private readonly List<SObject> records;
    private readonly Map<string, Set<string>> removed;
    private readonly Set<int> modified;

    public SObjectAccessDecision(List<SObject> records) : this(records, null, null) { }

    internal SObjectAccessDecision(List<SObject> records, Map<string, Set<string>> removed, Set<int> modified)
    {
        this.records = records ?? new List<SObject>();
        this.removed = removed ?? new Map<string, Set<string>>();
        this.modified = modified ?? new Set<int>();
    }

    public List<SObject> getRecords() => records;
    public Map<string, Set<string>> getRemovedFields() => removed;
    public Set<int> getModifiedIndexes() => modified;
}

public static partial class Security
{
    public static SObjectAccessDecision stripInaccessible(AccessType accessType, List<SObject> records) => stripInaccessible(accessType, records, true);

    public static SObjectAccessDecision stripInaccessible(AccessType accessType, List<SObject> records, bool enforceRootObjectCRUD)
    {
        if (records == null) throw new NullPointerException("Argument cannot be null.");
        if (records.FirstOrDefault(r => r != null)?.ApiName == "AggregateResult")
            throw new InvalidParameterValueException("AggregateResult SObject types are not supported");
        var grant = SecurityRuntime.Effective();
        if (grant == null || records.Count == 0) return StripUnrestricted(accessType, records);
        return Wide19DStrip(grant, accessType, records, enforceRootObjectCRUD);
    }
}
