namespace Apex.System;

public partial class SObject
{
    private bool triggerReadOnly;
    internal bool MissingParent;
    private List<Database.Error> triggerErrors;

    internal void FreezeForTrigger() => triggerReadOnly = true;

    private void CheckWritable()
    {
        if (triggerReadOnly) throw new FinalException("Record is read-only");
    }

    internal void PutInternal(string field, object value) => fields[field] = Coerce(field, value);

    internal void RestoreFields(SObject snapshot)
    {
        fields.Clear();
        foreach (var pair in snapshot.fields) fields[pair.Key] = pair.Value;
    }

    internal void DropField(string field) => fields.Remove(field);

    internal IEnumerable<KeyValuePair<string, object>> RawFields => fields;

    public void addError(string message) => AddTriggerError(null, message);
    public void addError(string message, bool escape) => AddTriggerError(null, message);
    public void addError(Exception error) => AddTriggerError(null, error?.getMessage());
    public void addError(Exception error, bool escape) => AddTriggerError(null, error?.getMessage());
    public void addError(string fieldName, string message) => AddTriggerError(fieldName, message);
    public void addError(string fieldName, string message, bool escape) => AddTriggerError(fieldName, message);
    public void addError(SObjectField field, string message) => AddTriggerError(field?.getDescribe()?.getName(), message);
    public void addError(SObjectField field, string message, bool escape) => AddTriggerError(field?.getDescribe()?.getName(), message);

    internal void AddFieldError(string field, string message) => AddTriggerError(field, message);

    public bool hasErrors() => triggerErrors is { Count: > 0 } || strayErrors is { Count: > 0 };
    public List<Database.Error> getErrors() => strayErrors != null ? new List<Database.Error>(strayErrors.Concat(triggerErrors ?? new())) : triggerErrors == null ? new() : new List<Database.Error>(triggerErrors);
    public void clearErrors() { triggerErrors = null; strayErrors = null; }

    internal void CopyErrorsTo(SObject target)
    {
        if (triggerErrors is not { Count: > 0 } || ReferenceEquals(this, target)) return;
        (target.triggerErrors ??= new()).AddRange(triggerErrors);
    }

    private void AddTriggerError(string field, string message)
    {
        BeforeTriggerError(field);
        var error = new Database.Error { statusCode = StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, message = message ?? "Trigger rejected the record" };
        if (!string.IsNullOrWhiteSpace(field))
        {
            field = field.Substring(field.LastIndexOf('.') + 1);
            var known = SchemaCatalog.Contains(ApiName) ? SchemaCatalog.GetType(ApiName).getDescribe().fields.getMap().get(field) : null;
            error.AddField(known?.getDescribe().getName() ?? field);
        }

        if (AddStray(error)) return;
        (triggerErrors ??= new()).add(error);
    }
}

public partial class Map<TKey, TValue>
{
    // Trigger.newMap and Trigger.oldMap assigned to Map<Id, Account>.
    public static implicit operator Map<TKey, TValue>(Map<ID, SObject> source)
    {
        if (source == null) return null;
        if (source is Map<TKey, TValue> same) return same;
        var result = new Map<TKey, TValue>();
        foreach (var pair in source) result[(TKey)(object)pair.Key] = (TValue)(object)pair.Value;
        return result;
    }
}

public static partial class TriggerErrors
{
    public static void Add(object owner, string member, object first, object second = null, object third = null)
    {
        if (owner == null) throw new NullPointerException(ApexExceptions.NullMessage);
        member = member.TrimStart('@');
        if (owner is SObject record && IsField(record, member))
        {
            record.AddFieldError(member, Text(first));
            return;
        }

        const global::System.Reflection.BindingFlags flags = global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.NonPublic |
            global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.Static | global::System.Reflection.BindingFlags.IgnoreCase | global::System.Reflection.BindingFlags.FlattenHierarchy;
        var type = owner.GetType();
        var property = type.GetProperty(member, flags);
        var field = property == null ? type.GetField(member, flags) : null;
        if (property == null && field == null)
        {
            if (owner is SObject fallback) { fallback.AddFieldError(member, Text(first)); return; }
            throw new SObjectException("Invalid field " + member + " for " + type.Name);
        }

        var target = property != null ? property.GetValue(owner) : field.GetValue(owner);
        if (target == null) throw new NullPointerException(ApexExceptions.NullMessage);
        if (target is not SObject held)
        {
            if (Wide5AObject.UserAddError(target, first, second, third)) return;
            throw new SObjectException("addError is not available on " + target.GetType().Name);
        }
        if (second == null || second is bool) held.addError(Text(first));
        else held.addError(first is SObjectField token ? token.getDescribe().getName() : Text(first), Text(second));
    }

    private static bool IsField(SObject record, string member) =>
        member.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || record.isSet(member) ||
        (SchemaCatalog.Contains(record.ApiName) && SchemaCatalog.GetType(record.ApiName).getDescribe().fields.getMap().get(member) != null);

    private static string Text(object value) => value is global::System.Exception error ? error.Message : Convert.ToString(value);
}
