namespace Apex.System;

public partial class SObject
{
    // A detached copy that keeps queried-row state.
    internal SObject DetachedCopy()
    {
        var copy = (SObject)MemberwiseClone();
        copy.fields = new Dictionary<string, object>(fields, fields.Comparer);
        copy.parents = new Dictionary<string, SObject>(parents, parents.Comparer);
        copy.children = new Dictionary<string, List<SObject>>(children, children.Comparer);
        copy.putParents = Detach(putParents);
        copy.clearedParents = Detach(clearedParents);
        copy.selected = Detach(selected);
        copy.stripped = Detach(stripped);
        copy.assignedParents = Detach(assignedParents);
        copy.nameFields = Detach(nameFields);
        if (formattedFields != null) copy.formattedFields = new Dictionary<string, object>(formattedFields, formattedFields.Comparer);
        copy.triggerReadOnly = false;
        return copy;
    }

    private static HashSet<string> Detach(HashSet<string> set) => set == null ? null : new HashSet<string>(set, set.Comparer);
}

public partial class SObjectAccessDecision
{
    public override string ToString() => Wide17CCompat.Record("SObjectAccessDecision", ("modifiedIndexes", modified), ("records", records), ("removedFields", removed));
}

public static partial class Security
{
    private static SObjectAccessDecision StripUnrestricted(AccessType type, List<SObject> records)
    {
        var output = new List<SObject>();
        var removed = new Map<string, Set<string>>();
        var modified = new Set<int>();
        for (var i = 0; i < records.Count; i++)
        {
            var changed = false;
            output.Add(StripTree(type, records[i], removed, ref changed));
            if (changed) modified.add(i);
        }
        return new SObjectAccessDecision(output, removed, modified);
    }

    private static string ReadOnlyField(AccessType type, SObject record, string name)
    {
        if (SecurityRuntime.Same(name, "Id")) return null;
        if (SecurityRuntime.AuditFields.Contains(name)) return SecurityRuntime.AuditFields.First(a => SecurityRuntime.Same(a, name));
        var field = SecurityRuntime.FieldOf(record.ApiName, name);
        if (field == null) return null;
        var create = type == AccessType.CREATABLE || type == AccessType.UPSERTABLE && record.Id == null;
        if (field.isCalculated() || field.isAutoNumber()) return field.getName();
        if (!create && !field.SchemaUpdateable && field.SchemaCreateable) return field.getName();
        if (SecurityRuntime.Same(name, "Name") && record.ApiName is "Contact" or "Lead" or "User") return field.getName();
        return null;
    }

    private static SObject StripTree(AccessType type, SObject record, Map<string, Set<string>> removed, ref bool changed)
    {
        if (record == null) return null;
        var copy = record.DetachedCopy();
        if (type == AccessType.READABLE) return copy;
        foreach (var pair in record.FlatFields)
        {
            if (pair.Value == null || ReadOnlyField(type, record, pair.Key) is not { } name) continue;
            var set = removed.get(record.ApiName);
            if (set == null) removed.put(record.ApiName, set = new Set<string>());
            set.add(name);
            copy.DropField(pair.Key);
            changed = true;
        }
        foreach (var pair in record.GetParents())
            if (pair.Value != null) copy.putSObject(pair.Key, StripTree(type, pair.Value, removed, ref changed));
        foreach (var pair in record.GetChildren())
        {
            if (pair.Value == null) continue;
            var kids = new List<SObject>();
            foreach (var kid in pair.Value) kids.add(StripTree(type, kid, removed, ref changed));
            copy.putSObjects(pair.Key, kids);
        }
        return copy;
    }
}

public static partial class ApprovalRuntime
{
    private static Failure Missing(string field)
    {
        var failure = Fail(StatusCode.REQUIRED_FIELD_MISSING, "missing required field: [" + field + "]");
        failure.Error.AddField(field);
        return failure;
    }
}

public static partial class Approval
{
    private static string Props(string type, params (string Name, object Value)[] props) =>
        "Approval." + type + "[" + string.Concat(props.Select(p => p.Name + "=" + Wide17CCompat.Show(p.Value) + ";")) + "]";

    public partial class ProcessSubmitRequest
    {
        public override string ToString() => Props("ProcessSubmitRequest", ("getObjectId", objectId), ("getProcessDefinitionNameOrId", processDefinitionNameOrId),
            ("getSkipEntryCriteria", skipEntryCriteria), ("getSubmitterId", submitterId));
    }

    public partial class ProcessWorkitemRequest
    {
        public override string ToString() => Props("ProcessWorkitemRequest", ("getAction", action), ("getWorkitemId", workitemId));
    }

    public partial class ProcessResult
    {
        public override string ToString() => Props("ProcessResult", ("getActorIds", actorIds), ("getEntityId", entityId), ("getErrors", errors),
            ("getInstanceId", instanceId), ("getInstanceStatus", instanceStatus), ("getNewWorkitemIds", newWorkitemIds), ("isSuccess", success));
    }

    private static ID RecordId(SObject record, int index) => record?.Id ?? throw new StringException("Invalid id at index " + index + ": null");
}
