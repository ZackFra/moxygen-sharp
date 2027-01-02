using Apex.SObjects;

namespace Apex.System;

public partial class SObject
{
    private bool cloned;

    public ID CreatedById
    {
        get => DataCompatRuntime.AsId(get("CreatedById"));
        set => put("CreatedById", value);
    }

    public ID LastModifiedById
    {
        get => DataCompatRuntime.AsId(get("LastModifiedById"));
        set => put("LastModifiedById", value);
    }

    public Datetime SystemModstamp
    {
        get => AsDatetime(get("SystemModstamp"));
        set => put("SystemModstamp", value);
    }

    public User CreatedBy => AuditUser("CreatedBy");
    public User LastModifiedBy => AuditUser("LastModifiedBy");

    private User AuditUser(string relationship)
    {
        if (FromJson && !parents.ContainsKey(relationship)) return null;
        var user = getSObject(relationship);
        if (user == null && DataCompatRuntime.AsId(get(relationship + "Id")) is { } id && id == UserInfo.getUserId())
        {
            LocalDatabase.QueryHandler?.Invoke("SELECT Id FROM User LIMIT 1", new Map<string, object>());
            user = getSObject(relationship);
        }

        if (user == null || user is User) return (User)user;
        var typed = new User();
        foreach (var pair in user.fields) typed.fields[pair.Key] = pair.Value;
        return typed;
    }

    public bool isClone() => cloned;

    // Full internal copy used for snapshots.
    public SObject CopyRecord()
    {
        var copy = SchemaCatalog.NewSObject(ApiName);
        foreach (var pair in fields) copy.put(pair.Key, pair.Value);
        return copy;
    }

    public dynamic clone() => clone(false, false, false, false);
    public dynamic clone(bool preserveId) => clone(preserveId, false, false, false);
    public dynamic clone(bool preserveId, bool isDeepClone) => clone(preserveId, isDeepClone, false, false);
    public dynamic clone(bool preserveId, bool isDeepClone, bool preserveReadonlyTimestamps) => clone(preserveId, isDeepClone, preserveReadonlyTimestamps, false);

    public dynamic clone(bool preserveId, bool isDeepClone, bool preserveReadonlyTimestamps, bool preserveAutonumber)
    {
        var copy = SchemaCatalog.NewSObject(ApiName);
        copy.cloned = true;
        copy.selected = selected;
        copy.Wide23DaccessorFields = Wide23DaccessorFields; copy.Wide23DaccessorLists = Wide23DaccessorLists;
        copy.FieldOrder = FieldOrder;
        copy.related = related;
        copy.W23BCopyNamedParents(this);
        copy.LiveFormulas = LiveFormulas;
        copy.dmlOptions = dmlOptions;
        copy.CopyQueriedInputs(this);
        CopyJsonShown(copy);
        var describe = preserveAutonumber || !SchemaCatalog.Contains(ApiName) ? null : SchemaCatalog.GetType(ApiName).getDescribe().fields.getMap();
        foreach (var pair in fields)
        {
            if (!preserveId && string.Equals(pair.Key, "Id", StringComparison.OrdinalIgnoreCase)) continue;
            if (!preserveReadonlyTimestamps && IsAuditField(pair.Key)) continue;
            if (describe?.get(pair.Key)?.getDescribe().Metadata?.AutoNumber == true) continue;
            copy.put(pair.Key, pair.Value);
        }

        foreach (var pair in parents)
        {
            copy.parents[pair.Key] = isDeepClone && pair.Value != null ? (SObject)pair.Value.clone(true, true, true, true) : pair.Value;
        }

        foreach (var pair in children)
        {
            copy.children[pair.Key] = isDeepClone && pair.Value != null
                ? new List<SObject>(pair.Value.Select(child => child == null ? null : (SObject)child.clone(true, true, true, true)))
                : pair.Value;
        }

        return copy;
    }

    private static bool IsAuditField(string name) => name.ToLowerInvariant() is
        "createddate" or "createdbyid" or "lastmodifieddate" or "lastmodifiedbyid" or "systemmodstamp";
}
