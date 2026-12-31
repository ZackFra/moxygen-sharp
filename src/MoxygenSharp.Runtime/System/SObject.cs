using Apex.SObjects;

namespace Apex.System;

public class SObject
{
    private readonly Dictionary<string, object> fields = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SObject> parents = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<SObject>> children = new(StringComparer.OrdinalIgnoreCase);

    public SObject() : this("SObject") { }

    public SObject(string apiName)
    {
        ApiName = apiName;
    }

    public string ApiName { get; }

    public ID Id
    {
        get => get("Id") as ID ?? (get("Id") is string s ? ID.valueOf(s) : null);
        set => put("Id", value);
    }

    public ID id
    {
        get => Id;
        set => Id = value;
    }

    public virtual SObjectType getSObjectType() => SchemaCatalog.GetType(ApiName);

    public object get(string fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        if (fieldName.Contains('.'))
        {
            return getSObject(fieldName.Substring(0, fieldName.IndexOf('.')))
                ?.get(fieldName.Substring(fieldName.IndexOf('.') + 1));
        }

        return fields.TryGetValue(fieldName, out var value) ? value : null;
    }

    public object get(SObjectField field) => get(field?.getDescribe()?.getName());

    public object put(string fieldName, object value)
    {
        fields.TryGetValue(fieldName, out var previous);
        if (value is string s && fieldName.EndsWith("Id", StringComparison.OrdinalIgnoreCase) && s.Length is 15 or 18)
        {
            value = ID.valueOf(s);
        }

        fields[fieldName] = value;
        return previous;
    }

    public object put(SObjectField field, object value) => put(field.getDescribe().getName(), value);

    public SObject getSObject(string relationshipName)
    {
        if (parents.TryGetValue(relationshipName, out var parent))
        {
            return parent;
        }

        var fieldName = relationshipName.EndsWith("__r", StringComparison.OrdinalIgnoreCase)
            ? relationshipName.Substring(0, relationshipName.Length - 3) + "__c"
            : relationshipName + "Id";
        if (string.Equals(relationshipName, "Owner", StringComparison.OrdinalIgnoreCase))
        {
            fieldName = "OwnerId";
        }

        var relatedId = get(fieldName) as ID ?? (get(relationshipName + "Id") as ID);
        return relatedId == null ? null : LocalDatabase.GetById(relatedId);
    }

    public void putSObject(string relationshipName, SObject value) => parents[relationshipName] = value;

    public List<SObject> getSObjects(string relationshipName) =>
        children.TryGetValue(relationshipName, out var records) ? records : null;

    public void putSObjects(string relationshipName, List<SObject> records) => children[relationshipName] = records;

    public Map<string, object> getPopulatedFieldsAsMap()
    {
        var map = new Map<string, object>();
        foreach (var pair in fields)
        {
            map.put(pair.Key, pair.Value);
        }

        return map;
    }

    public bool isSet(string fieldName) => fields.ContainsKey(fieldName);
    public void clear() => fields.Clear();

    public SObject clone()
    {
        return clone(false, true, false, false);
    }

    public SObject clone(bool preserveId, bool isDeepClone, bool preserveReadonlyTimestamps, bool preserveAutonumber)
    {
        var copy = SchemaCatalog.NewSObject(ApiName);
        foreach (var pair in fields)
        {
            if (!preserveId && string.Equals(pair.Key, "Id", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            copy.put(pair.Key, pair.Value);
        }

        return copy;
    }

    public override string ToString() => ApiName + ":" + (Id?.ToString() ?? "null");
    public string toString() => ToString();
}
