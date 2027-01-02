namespace Apex.System;

public class SObjectAccessDecision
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
        var grant = SecurityRuntime.Current();
        // Unrestricted users keep the records they passed in.
        if (grant == null || records.Count == 0) return new SObjectAccessDecision(records);

        var stripper = new Stripper(grant, accessType);
        var root = records.FirstOrDefault(r => r != null);
        if (enforceRootObjectCRUD && root != null && !stripper.Allows(root))
        {
            throw new NoAccessException($"No access to entity: {root.ApiName}");
        }

        var output = new List<SObject>();
        var modified = new Set<int>();
        for (var i = 0; i < records.Count; i++)
        {
            stripper.Changed = false;
            output.Add(records[i] == null ? null : stripper.Strip(records[i]));
            if (stripper.Changed) modified.add(i);
        }

        return new SObjectAccessDecision(output, stripper.Removed, modified);
    }

    private sealed class Stripper
    {
        private readonly SecurityRuntime.Grant grant;
        private readonly AccessType type;
        public readonly Map<string, Set<string>> Removed = new();
        public bool Changed;

        public Stripper(SecurityRuntime.Grant grant, AccessType type) { this.grant = grant; this.type = type; }

        private AccessOp Op(SObject record) => type switch
        {
            AccessType.READABLE => AccessOp.Read,
            AccessType.CREATABLE => AccessOp.Create,
            AccessType.UPDATABLE => AccessOp.Edit,
            _ => record.Id == null ? AccessOp.Create : AccessOp.Edit
        };

        public bool Allows(SObject record) => SecurityRuntime.Can(grant, record.ApiName, Op(record));

        private void Remove(string target, string field)
        {
            var set = Removed.get(target);
            if (set == null) Removed.put(target, set = new Set<string>());
            set.add(field);
            Changed = true;
        }

        private bool Keeps(string target, string name, AccessOp op)
        {
            if (SecurityRuntime.Same(name, "Id")) return true;
            if (!SecurityRuntime.Can(grant, target, op)) return false;
            var field = SecurityRuntime.FieldOf(target, name);
            if (field == null) return true;
            if (op == AccessOp.Read) return SecurityRuntime.HasFieldGrant(grant, target, field, op);
            if (SecurityRuntime.AuditFields.Contains(name)) return false;
            if (!(op == AccessOp.Create ? field.SchemaCreateable : field.SchemaUpdateable)) return false;
            return SecurityRuntime.HasFieldGrant(grant, target, field, op);
        }

        public SObject Strip(SObject record)
        {
            var target = SecurityRuntime.Canonical(record.ApiName);
            var op = Op(record);
            var copy = SchemaCatalog.NewSObject(target);
            foreach (var pair in record.getPopulatedFieldsAsMap())
            {
                if (Keeps(target, pair.Key, op)) copy.put(pair.Key, pair.Value);
                else
                {
                    Remove(target, SecurityRuntime.FieldOf(target, pair.Key)?.getName() ?? pair.Key);
                    if (op == AccessOp.Read) copy.MarkStripped(pair.Key);
                }
            }

            if (op == AccessOp.Read && record.QueriedFields != null)
            {
                foreach (var name in record.QueriedFields)
                {
                    if (record.isSet(name) || SecurityRuntime.FieldOf(target, name) is not { } field || Keeps(target, name, op)) continue;
                    Remove(target, field.getName());
                    copy.MarkStripped(field.getName());
                }
            }

            foreach (var pair in record.GetParents())
            {
                var lookup = SecurityEnforcement.Relationship(target, pair.Key);
                if (lookup != null && !Keeps(target, lookup.getName(), AccessOp.Read)) { Remove(target, lookup.getName()); continue; }
                if (pair.Value == null) { copy.putSObject(pair.Key, null); continue; }
                var parent = SecurityRuntime.Canonical(pair.Value.ApiName);
                if (!Allows(pair.Value))
                {
                    foreach (var name in pair.Value.getPopulatedFieldsAsMap().Keys) Remove(parent, name);
                    copy.putSObject(pair.Key, null);
                    continue;
                }

                copy.putSObject(pair.Key, Strip(pair.Value));
            }

            foreach (var pair in record.GetChildren())
            {
                if (pair.Value == null) continue;
                var first = pair.Value.FirstOrDefault(c => c != null);
                if (first != null && !Allows(first)) { Remove(target, pair.Key); if (op == AccessOp.Read) copy.MarkStripped(pair.Key); continue; }
                copy.putSObjects(pair.Key, new List<SObject>(pair.Value.Select(c => c == null ? null : Strip(c))));
            }

            return copy;
        }
    }
}
