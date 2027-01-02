namespace Apex.System;

public enum SObjectDescribeOptions { DEFAULT, DEFERRED, FULL }

public partial class Schema
{
    public static List<DescribeSObjectResult> describeSObjects(IEnumerable<string> sObjectTypes) =>
        describeSObjects(sObjectTypes, SObjectDescribeOptions.DEFAULT);

    public static List<DescribeSObjectResult> describeSObjects(IEnumerable<string> sObjectTypes, SObjectDescribeOptions options)
    {
        if (sObjectTypes == null) throw new NullPointerException("Argument 1 cannot be null");
        var results = new List<DescribeSObjectResult>();
        foreach (var name in sObjectTypes)
        {
            if (string.Equals(name, "Activity", StringComparison.OrdinalIgnoreCase)) throw new NoAccessException("Entity: Activity is not api accessible");
            if (!SchemaCatalog.Contains(name) || Wide7BCompat.IsPhantom(name)) throw new InvalidParameterValueException("Invalid sobject provided. The Schema.describeSObject() methods does not support the " + (name ?? "null") + " sobject as a parameter. The sobject provided does not exist.");
            results.add(SchemaCatalog.GetType(name).getDescribe(options));
        }

        return results;
    }

    // Salesforce returns lowercase keys and looks them up case-insensitively.
    public static Map<string, SObjectType> UserGlobalDescribe()
    {
        var map = new Map<string, SObjectType>(ProjectNamespace.Comparer) { GlobalDescribe = true };
        foreach (var pair in SchemaCatalog.GlobalDescribe()) if (!Wide7BCompat.IsPhantom(pair.Key)) map.put(ProjectNamespace.Qualified(pair.Key).ToLowerInvariant(), pair.Value);
        return map;
    }
}

public partial class SObjectType
{
    public FieldMapView fields => describe.fields;
    public DescribeSObjectResult getDescribe(SObjectDescribeOptions options) => describe.With(options);
    public string getName() => describe.getName();
    public string getLabel() => describe.getLabel();
    public string getLabelPlural() => describe.getLabelPlural();
    public string getLocalName() => describe.getLocalName();
    public string getKeyPrefix() => describe.getKeyPrefix();
    public bool isCustom() => describe.isCustom();
    public bool isCustomSetting() => describe.isCustomSetting();
    public bool isSearchable() => describe.isSearchable();
    public List<ChildRelationship> getChildRelationships() => describe.getChildRelationships();
    public List<RecordTypeInfo> getRecordTypeInfos() => describe.getRecordTypeInfos();
    public Map<string, RecordTypeInfo> getRecordTypeInfosByDeveloperName() => describe.getRecordTypeInfosByDeveloperName();
    public Map<string, RecordTypeInfo> getRecordTypeInfosByName() => describe.getRecordTypeInfosByName();
    public Map<ID, RecordTypeInfo> getRecordTypeInfosById() => describe.getRecordTypeInfosById();
}

public partial class ChildRelationship
{
    public bool isCascadeDelete()
    {
        var field = getField()?.getDescribe();
        if (Known is { } k) return k.Cascade;
        return field != null && (field.InternalCascade || DataCompatRuntime.IsStandardCascade(def.ChildObject, def.FieldName));
    }

    public bool isRestrictedDelete() => Known?.Restrict ?? getField()?.getDescribe().isRestrictedDelete() == true;
    public bool isDeprecatedAndHidden() => false;
}
