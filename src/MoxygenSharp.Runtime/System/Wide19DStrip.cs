namespace Apex.System;

public partial class DescribeFieldResult
{
    // Whether the schema lets anyone write this field, as a default org describes it.
    internal bool Wide19DWritable(bool create)
    {
        if (!(create ? SchemaCreateable : SchemaUpdateable)) return false;
        if (IsGeo || OnMetadata) return true;
        if (Org is { } o) return o.Has(create ? OrgACompat.F.Createable : OrgACompat.F.Updateable);
        return !IsSystemManaged;
    }
}

public partial class SObject
{
    // A stripped copy of a queried row still refuses fields the query left out.
    internal void KeepSelection(SObject source)
    {
        if (source.selected == null) return;
        selected = new HashSet<string>(source.selected, source.selected.Comparer);
        if (stripped != null) selected.ExceptWith(stripped);
    }

    internal IEnumerable<string> QueriedChildren() => selected == null ? Enumerable.Empty<string>() : selected.Where(n => n.StartsWith('(') && !children.ContainsKey(n[1..])).Select(n => n[1..]);
}

// stripInaccessible for restricted users, observed on a live org.
public static partial class Security
{
    private static SObjectAccessDecision Wide19DStrip(SecurityRuntime.Grant grant, AccessType accessType, List<SObject> records, bool enforceRootObjectCRUD)
    {
        var stripper = new Wide19DStripper(grant, accessType);
        if (enforceRootObjectCRUD)
        {
            var checkedTypes = new HashSet<(string, bool)>();
            foreach (var r in records)
                if (r != null && checkedTypes.Add((r.ApiName, r.Id == null)) && !stripper.Allows(r)) throw new NoAccessException("No access to entity");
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

    private sealed class Wide19DStripper
    {
        private readonly SecurityRuntime.Grant grant;
        private readonly AccessType type;
        public readonly Map<string, Set<string>> Removed = new();
        public bool Changed;

        public Wide19DStripper(SecurityRuntime.Grant grant, AccessType type) { this.grant = grant; this.type = type; }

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
            if (op != AccessOp.Read && (SecurityRuntime.AuditFields.Contains(name) || !field.Wide19DWritable(op == AccessOp.Create))) return false;
            return SecurityRuntime.HasFieldGrant(grant, target, field, op);
        }

        private static string ChildType(string target, string relation) => SchemaCatalog.Contains(target) ? SchemaCatalog.GetType(target).getDescribe().getChildRelationships()
            .FirstOrDefault(c => SecurityRuntime.Same(c.getRelationshipName(), relation))?.getChildSObject()?.ToString() : null;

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
                    copy.MarkStripped(pair.Key);
                }
            }

            if (record.QueriedFields != null)
            {
                foreach (var name in record.QueriedFields)
                {
                    if (record.isSet(name) || SecurityRuntime.FieldOf(target, name) is not { } field || Keeps(target, name, op)) continue;
                    Remove(target, field.getName());
                    copy.MarkStripped(field.getName());
                }
            }
            copy.KeepSelection(record);

            // Parents are judged on their own, even when the lookup to them is hidden.
            foreach (var pair in record.GetParents())
            {
                var lookup = SecurityEnforcement.Relationship(target, pair.Key);
                if (lookup != null && !record.isSet(lookup.getName()) && !Keeps(target, lookup.getName(), AccessOp.Read)) Remove(target, lookup.getName());
                if (pair.Value == null) { copy.putSObject(pair.Key, null); continue; }
                copy.putSObject(pair.Key, Strip(pair.Value));
            }

            foreach (var name in record.QueriedChildren())
                if (ChildType(target, name) is { } child && !SecurityRuntime.Can(grant, child, type == AccessType.UPSERTABLE ? AccessOp.Create : op)) Remove(target, name);

            foreach (var pair in record.GetChildren())
            {
                if (pair.Value == null) continue;
                var first = pair.Value.FirstOrDefault(c => c != null);
                if (first != null)
                {
                    if (!Allows(first)) { copy.putSObjects(pair.Key, new List<SObject>()); continue; }
                }
                else if (ChildType(target, pair.Key) is { } child
                    && !SecurityRuntime.Can(grant, child, type == AccessType.UPSERTABLE ? AccessOp.Create : op))
                {
                    Remove(target, pair.Key);
                    copy.putSObjects(pair.Key, new List<SObject>());
                    continue;
                }
                copy.putSObjects(pair.Key, new List<SObject>(pair.Value.Select(c => c == null ? null : Strip(c))));
            }
            return copy;
        }
    }
}
