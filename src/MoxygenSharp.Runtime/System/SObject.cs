using Apex.SObjects;

namespace Apex.System;

public partial class SObject
{
    private Dictionary<string, object> fields = new(ProjectNamespace.Comparer);
    private Dictionary<string, SObject> parents = new(ProjectNamespace.Comparer);
    private Dictionary<string, List<SObject>> children = new(ProjectNamespace.Comparer);

    public SObject() : this("SObject") { }

    public SObject(string apiName)
    {
        ApiName = apiName;
    }

    public string ApiName { get; }

    public ID Id
    {
        get => get("Id") as ID ?? (get("Id") is string { Length: > 0 } s ? ID.valueOf(s) : null);
        set => put("Id", value);
    }

    public ID id
    {
        get => Id;
        set => Id = value;
    }

    public ID ID
    {
        get => Id;
        set => Id = value;
    }

    public bool IsDeleted
    {
        get => Peek("IsDeleted") is bool deleted && deleted;
        set => put("IsDeleted", value);
    }

    public Datetime CreatedDate
    {
        get => AsDatetime(get("CreatedDate"));
        set => put("CreatedDate", value);
    }

    public Datetime LastModifiedDate
    {
        get => AsDatetime(get("LastModifiedDate"));
        set => put("LastModifiedDate", value);
    }

    public ID OwnerId
    {
        get => get("OwnerId") as ID;
        set => put("OwnerId", value);
    }

    public ID RecordTypeId
    {
        get => get("RecordTypeId") as ID;
        set => put("RecordTypeId", value);
    }

    public SObject Owner { get => getSObject("Owner"); set => AssignParent("Owner", value); }
    public RecordType RecordType { get => getSObject("RecordType") as RecordType; set => AssignParent("RecordType", value); }

    public string Name { get => TextField("Name"); set => put("Name", value); }
    public string FirstName { get => TextField("FirstName"); set => put("FirstName", value); }
    public string LastName { get => TextField("LastName"); set => put("LastName", value); }
    public string Type { get => TextField("Type"); set => put("Type", value); }
    public string Subject { get => TextField("Subject"); set => put("Subject", value); }
    public string Status { get => TextField("Status"); set => put("Status", value); }
    public string Email { get => TextField("Email"); set => put("Email", value); }
    public string Phone { get => TextField("Phone"); set => put("Phone", value); }
    public string Channel { get => TextField("Channel"); set => put("Channel", value); }
    public string Description { get => TextField("Description"); set => put("Description", value); }

    private Database.DMLOptions dmlOptions;

    public void setOptions(Database.DMLOptions options) => dmlOptions = options ?? throw new NullPointerException("Argument cannot be null.");
    public Database.DMLOptions getOptions() => dmlOptions;

    public virtual SObjectType getSObjectType() => SchemaCatalog.GetType(ApiName);

    public object get(string fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        if (ProjectNamespace.Prefix != null) fieldName = ProjectNamespace.Local(fieldName);
        if (fieldName.Length == 17) RequireField(fieldName);

        if (fieldName.Contains('.'))
        {
            W23BRefuseDotted(fieldName);
            if (fieldName[0] == '.' || fieldName[^1] == '.' || fieldName.Contains("..")) RequireKnownField(fieldName);
            return getSObject(fieldName.Substring(0, fieldName.IndexOf('.')))
                ?.get(fieldName.Substring(fieldName.IndexOf('.') + 1));
        }

        if (stripped != null) CheckStripped(fieldName);
        if (selected != null) CheckSelected(fieldName);
        else if (related != null) CheckRelated(fieldName);
        else if (nameFields != null) W23BCheckNamedField(fieldName);
        if (formattedFields != null && formattedFields.TryGetValue(fieldName, out var formatted)) return formatted;

        if (FormulaRuntime.IsCalculated(ApiName, fieldName))
        {
            if (HeldFormula(fieldName, out var held)) return held;
            return FormulaRuntime.Read(this, fieldName);
        }

        if (fields.TryGetValue(fieldName, out var value)) return W23BStoredValue(fieldName, value);
        RequireKnownField(fieldName);
        // Unset custom metadata checkboxes read as false without being populated.
        if (ApiName != null && ApiName.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase))
            return SoqlCompat.Field(ApiName, fieldName)?.getType() == DisplayType.BOOLEAN ? false : null;
        return fieldName.EndsWith("Address", StringComparison.OrdinalIgnoreCase) ? Address.Lookup(this, fieldName) : null;
    }

    internal object GetStoredField(string fieldName) =>
        fields.TryGetValue(fieldName, out var value) ? Coerce(fieldName, value) : null;

    private static Datetime AsDatetime(object value)
    {
        if (value is Datetime datetime)
        {
            return datetime;
        }

        if (value is Date date)
        {
            return date.toDatetime();
        }

        if (value is string text && !string.IsNullOrWhiteSpace(text))
        {
            return Datetime.valueOf(text);
        }

        return null;
    }

    private object Coerce(string fieldName, object value)
    {
        if (value is long or int && SoqlCompat.Field(ApiName, fieldName)?.getType() is var numeric and (DisplayType.DATETIME or DisplayType.TIME))
            return numeric == DisplayType.TIME ? Time.newInstance(0, 0, 0, (int)(Convert.ToInt64(value) % 86400000)) : Wide6ACompat.EpochDatetime(value);
        if (value is not string text || string.IsNullOrWhiteSpace(text))
        {
            return value;
        }

        var field = SchemaCatalog.GetType(ApiName)?.getDescribe()?.fields?.getMap()?.get(fieldName);
        var display = field?.getDescribe()?.getType();
        if (display == DisplayType.BASE64)
        {
            try
            {
                return new Blob(Convert.FromBase64String(text));
            }
            catch (FormatException)
            {
                return Blob.valueOf(text);
            }
        }

        if (display == DisplayType.TIME)
        {
            return ParseTime(text) ?? value;
        }

        if (display == DisplayType.DATETIME || display == DisplayType.DATE ||
            fieldName.EndsWith("Date", StringComparison.OrdinalIgnoreCase) ||
            fieldName.EndsWith("DateTime", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                if (display == DisplayType.DATE || (text.Length == 10 && text[4] == '-'))
                {
                    return Date.valueOf(text);
                }

                if (display == DisplayType.DATETIME && Wide6ACompat.EpochDatetime(text) is { } epoch) return epoch;
                return Datetime.valueOf(text);
            }
            catch (TypeException) when (display is DisplayType.DATE or DisplayType.DATETIME)
            {
                throw new SObjectException("Illegal assignment from String to " + (display == DisplayType.DATE ? "Date" : "Datetime"));
            }
        }

        if (display is DisplayType.REFERENCE or DisplayType.ID && text.Length is 15 or 18 && !Wide6CCompat.NamesMetadata(ApiName, text))
        {
            return ID.valueOf(text);
        }

        return value;
    }

    private bool IsIdField(string fieldName)
    {
        // DurableId holds text such as Account.Name.
        if (string.Equals(fieldName, "DurableId", StringComparison.OrdinalIgnoreCase)) return false;
        if (fieldName != null && fieldName.EndsWith("Id", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var display = SchemaCatalog.GetType(ApiName)?.getDescribe()?.fields?.getMap()?.get(fieldName)?.getDescribe()?.getType();
        return display is DisplayType.REFERENCE or DisplayType.ID;
    }

    private static ID AsRelatedId(object value)
    {
        if (value is ID id)
        {
            return id;
        }

        var text = Convert.ToString(value);
        return text != null && text.Length is 15 or 18 ? ID.valueOf(text) : null;
    }

    private static Time ParseTime(string text)
    {
        var trimmed = text.Trim().TrimEnd('Z');
        var parts = trimmed.Split(':', '.');
        if (parts.Length < 2 ||
            !int.TryParse(parts[0], out var hour) ||
            !int.TryParse(parts[1], out var minute))
        {
            return null;
        }

        var second = parts.Length > 2 && int.TryParse(parts[2], out var parsedSecond) ? parsedSecond : 0;
        var millisecond = parts.Length > 3 && int.TryParse(parts[3], out var parsedMs) ? parsedMs : 0;
        return Time.newInstance(hour, minute, second, millisecond);
    }

    public object get(SObjectField field) { RequireOwnField(field); return get(field?.getDescribe()?.getName()); }

    public object put(string fieldName, object value)
    {
        CheckWritable();
        if (ProjectNamespace.Prefix != null) fieldName = ProjectNamespace.Local(fieldName);
        value = ApexBoxing.Unbox(value);
        if (related != null) W23BNoteLinkWrite(fieldName);
        var existed = fields.TryGetValue(fieldName, out var previous);
        // No API name contains whitespace.
        if (!existed && fieldName != null && fieldName.Contains(' ') && KnownFor() is { } known && !known.Fields.Contains(fieldName) && CalledByUser())
            throw new SObjectException($"Invalid field {fieldName} for {ApiName}");
        if (!existed) CheckUserPut(fieldName, value, existed);
        if (value != null) value = CheckedPut(fieldName, value);
        if (value is string s && s.Length is 15 or 18 && IsIdField(fieldName) && !Wide6CCompat.NamesMetadata(ApiName, s))
        {
            value = ID.valueOf(s);
        }

        fields[fieldName] = Coerce(fieldName, value);
        return previous;
    }

    public object put(SObjectField field, object value) { CheckTokenOwner(field); return put(field.getDescribe().getName(), value); }

    public SObject getSObject(string relationshipName)
    {
        if (ProjectNamespace.Prefix != null) relationshipName = ProjectNamespace.Local(relationshipName);
        if (parents.TryGetValue(relationshipName, out var parent))
        {
            return parent;
        }

        if (selected != null || related != null || w23bNamedParents != null) CheckParentSelected(relationshipName);
        var fieldName = relationshipName.EndsWith("__r", StringComparison.OrdinalIgnoreCase)
            ? relationshipName.Substring(0, relationshipName.Length - 3) + "__c"
            : relationshipName + "Id";
        if (string.Equals(relationshipName, "Owner", StringComparison.OrdinalIgnoreCase))
        {
            fieldName = "OwnerId";
        }

        var relatedId = AsRelatedId(StoredOrFormula(fieldName)) ?? AsRelatedId(StoredOrFormula(relationshipName + "Id"));
        if (relatedId == null) RequireKnownParent(relationshipName);
        return relatedId == null ? null : LocalDatabase.GetById(relatedId);
    }

    private object StoredOrFormula(string name) => fields.ContainsKey(name) || stripped != null || FormulaRuntime.IsCalculated(ApiName, name) ? Peek(name) : null;

    public void putSObject(string relationshipName, SObject value) { parents[relationshipName] = value; NotePutParent(relationshipName, value); }
    public SObject getSObject(SObjectField field) => getSObject(field.getDescribe().getRelationshipName());
    public void putSObject(SObjectField field, SObject value) => putSObject(field.getDescribe().getRelationshipName(), value);

    public List<SObject> getSObjects(string relationshipName)
    {
        if (stripped != null) CheckStripped(relationshipName);
        if (children.TryGetValue(relationshipName, out var records)) return records;
        RequireKnownChild(relationshipName);
        return null;
    }

    public void putSObjects(string relationshipName, List<SObject> records) => children[relationshipName] = records;

    public Map<string, object> getPopulatedFieldsAsMap()
    {
        var map = new Map<string, object>();
        map.EnsureCapacity(fields.Count);
        Map<string, SObjectField> schema = null;
        foreach (var pair in fields)
        {
            var key = pair.Key;
            // The query engine can hand back lowercased field names.
            if (!key.Any(char.IsUpper) && ApiName != null && ApiName != "AggregateResult" && SchemaCatalog.Contains(ApiName))
            {
                schema ??= SchemaCatalog.GetType(ApiName).getDescribe().fields.getMap();
                key = schema.get(key)?.getDescribe().getName() ?? key;
            }
            map.put(key, formattedFields != null && formattedFields.TryGetValue(key, out var formatted) ? formatted : pair.Value);
        }

        return map;
    }

    // Apex includes populated parent relationships and child subqueries.
    public Map<string, object> UserPopulatedFields()
    {
        var map = getPopulatedFieldsAsMap();
        if (HideNullFields) map = WithoutNulls(map);
        if (Columns != null) map = Wide12BColumns.Shown(Columns, map);
        map = Arranged(map);
        Wide23DListAccessorFields(map);
        if (ProjectNamespace.Prefix != null)
        {
            var named = new Map<string, object>();
            foreach (var pair in map) named.put(ProjectNamespace.Qualified(pair.Key), pair.Value);
            map = named;
        }
        foreach (var pair in parents) if (pair.Value != null || clearedParents?.Contains(pair.Key) == true) map.put(pair.Key, pair.Value);
        foreach (var pair in children) if (pair.Value != null && pair.Value.Count > 0) map.put(pair.Key, pair.Value);
        return Listed(map);
    }

    public IEnumerable<KeyValuePair<string, SObject>> GetParents() => parents;

    public IEnumerable<KeyValuePair<string, List<SObject>>> GetChildren() => children;

    public bool isSet(string fieldName) => fields.ContainsKey(fieldName);
    public bool isSet(SObjectField field) => isSet(field.getDescribe().getName());
    public void clear() { CheckWritable(); fields.Clear(); }

    public override string ToString() => ApiName + ":" + (Id?.ToString() ?? "null");
    public string toString() => ApexText.Format(this);
}
