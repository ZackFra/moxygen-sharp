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

    public ID ID
    {
        get => Id;
        set => Id = value;
    }

    public bool IsDeleted
    {
        get => get("IsDeleted") is bool deleted && deleted;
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

    public SObject Owner => getSObject("Owner");
    public RecordType RecordType => getSObject("RecordType") as RecordType;

    public string Name { get => get("Name") as string; set => put("Name", value); }
    public string FirstName { get => get("FirstName") as string; set => put("FirstName", value); }
    public string LastName { get => get("LastName") as string; set => put("LastName", value); }
    public string Type { get => get("Type") as string; set => put("Type", value); }
    public string Subject { get => get("Subject") as string; set => put("Subject", value); }
    public string Status { get => get("Status") as string; set => put("Status", value); }
    public string Email { get => get("Email") as string; set => put("Email", value); }
    public string Phone { get => get("Phone") as string; set => put("Phone", value); }
    public string Channel { get => get("Channel") as string; set => put("Channel", value); }
    public string Description { get => get("Description") as string; set => put("Description", value); }

    private readonly List<string> errors = new();
    private Database.DMLOptions dmlOptions;

    public void setOptions(Database.DMLOptions options) => dmlOptions = options;
    public Database.DMLOptions getOptions() => dmlOptions;

    public void addError(string message) => errors.add(message ?? "Trigger rejected the record");
    public void addError(Exception error) => addError(error?.getMessage());
    public bool hasErrors() => errors.size() > 0;
    public List<string> getErrors() => errors;
    public void clearErrors() => errors.clear();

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

        if (FormulaRuntime.IsCalculated(ApiName, fieldName))
        {
            return FormulaRuntime.Read(this, fieldName);
        }

        if (fields.TryGetValue(fieldName, out var value)) return Coerce(fieldName, value);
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
            if (display == DisplayType.DATE || (text.Length == 10 && text[4] == '-'))
            {
                return Date.valueOf(text);
            }

            return Datetime.valueOf(text);
        }

        if (display is DisplayType.REFERENCE or DisplayType.ID && text.Length is 15 or 18)
        {
            return ID.valueOf(text);
        }

        return value;
    }

    private bool IsIdField(string fieldName)
    {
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

    public object get(SObjectField field) => get(field?.getDescribe()?.getName());

    public object put(string fieldName, object value)
    {
        fields.TryGetValue(fieldName, out var previous);
        if (value is string s && s.Length is 15 or 18 && IsIdField(fieldName))
        {
            value = ID.valueOf(s);
        }

        fields[fieldName] = Coerce(fieldName, value);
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

        var relatedId = AsRelatedId(get(fieldName)) ?? AsRelatedId(get(relationshipName + "Id"));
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

    public IEnumerable<KeyValuePair<string, SObject>> GetParents() => parents;

    public IEnumerable<KeyValuePair<string, List<SObject>>> GetChildren() => children;

    public bool isSet(string fieldName) => fields.ContainsKey(fieldName);
    public void clear() => fields.Clear();

    public dynamic clone()
    {
        return clone(false, true, false, false);
    }

    public dynamic clone(bool preserveId, bool isDeepClone, bool preserveReadonlyTimestamps, bool preserveAutonumber)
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
