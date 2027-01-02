using Apex.System;

namespace Apex.System;

public enum DisplayType
{
    STRING, String = STRING, BOOLEAN, INTEGER, DOUBLE, DATE, DATETIME, TIME, ID, REFERENCE, CURRENCY, PERCENT,
    PICKLIST, MULTIPICKLIST, TEXTAREA, PHONE, EMAIL, URL, ENCRYPTEDSTRING, DATACATEGORYGROUPREFERENCE,
    BASE64, ANYTYPE, COMPLEXVALUE, ADDRESS, LOCATION, COMBOBOX, JSON, LONG
}

public enum SoapType
{
    STRING, String = STRING, BOOLEAN, Boolean = BOOLEAN, INTEGER, Integer = INTEGER, DOUBLE, Double = DOUBLE,
    DATE, Date = DATE, DATETIME, DateTime = DATETIME, Datetime = DATETIME, TIME, Time = TIME, ID, Id = ID, ANYTYPE,
    LONG, Long = LONG, BASE64BINARY, ADDRESS, LOCATION, DECIMAL, Decimal = DECIMAL
}

public partial class Schema
{
    public static Map<string, SObjectType> getGlobalDescribe() => SchemaCatalog.GlobalDescribe();
    public static SchemaSObject Account => new("Account");
    public static SchemaSObject Contact => new("Contact");
    public static SchemaSObject Opportunity => new("Opportunity");
    public static SchemaSObject Lead => new("Lead");
    public static SchemaSObject Case => new("Case");
    public static SchemaSObject User => new("User");
    public static SchemaSObject Organization => new("Organization");
    public static SchemaSObject Task => new("Task");
    public static SchemaSObject Event => new("Event");

    public partial class PicklistEntry
    {
        public string value { get; }
        public string label { get; }
        private readonly bool active;
        private readonly bool defaultValue;
        private readonly string validFor;
        public PicklistEntry(string value, string label) : this(value, label, true, false) { }
        public PicklistEntry(string value, string label, bool active, bool defaultValue) : this(value, label, active, defaultValue, null) { }
        public PicklistEntry(string value, string label, bool active, bool defaultValue, string validFor)
        {
            this.value = value;
            this.label = label ?? value;
            this.active = active;
            this.defaultValue = defaultValue;
            this.validFor = validFor;
        }
        public string getValue() => value;
        public string getLabel() => label;
        public bool isActive() => active;
        public bool isDefaultValue() => defaultValue;
    }
}

public sealed class SchemaSObject
{
    private readonly SObjectType token;
    public SchemaSObject(string name) { token = SchemaCatalog.GetType(name); }
    public SObjectType SObjectType => token;
    public SObjectType getSObjectType() => token;
    public SObjectField Name => Field("Name");
    public SObjectField OwnerId => Field("OwnerId");
    public SObjectField ParentId => Field("ParentId");
    public SObjectField NumberOfEmployees => Field("NumberOfEmployees");
    public static implicit operator SObjectType(SchemaSObject value) => value?.token;

    private SObjectField Field(string fieldName) => token.getDescribe().fields.getMap().get(fieldName);
}

public partial class SObjectType
{
    private readonly string name;
    private readonly string keyPrefix;
    private readonly DescribeSObjectResult describe;

    public SObjectType(string name, string keyPrefix, FieldDef[] fields, ChildRelationshipDef[] children, bool isCustom)
    {
        this.name = name;
        this.keyPrefix = keyPrefix;
        describe = new DescribeSObjectResult(this, name, keyPrefix, fields, children, isCustom);
    }

    public static SObjectType Account => SchemaCatalog.GetType("Account");
    public static SObjectType Contact => SchemaCatalog.GetType("Contact");
    public static SObjectType Opportunity => SchemaCatalog.GetType("Opportunity");
    public static SObjectType Lead => SchemaCatalog.GetType("Lead");
    public static SObjectType Case => SchemaCatalog.GetType("Case");
    public static SObjectType User => SchemaCatalog.GetType("User");
    public static SObjectType Organization => SchemaCatalog.GetType("Organization");
    public static SObjectType Task => SchemaCatalog.GetType("Task");
    public static SObjectType Event => SchemaCatalog.GetType("Event");

    public DescribeSObjectResult getDescribe() => describe;
    public SObject newSObject() => SchemaCatalog.NewSObject(name);
    public SObject newSObject(ID id) 
    {
        Wide16CDescribe.CheckId(name, keyPrefix, id);
        var record = newSObject();
        if (id != null || SecurityRuntime.InEngine) record.Id = id;
        return record;
    }

    public bool isAccessible() => SecurityRuntime.Can(name, AccessOp.Read);
    public bool isCreateable() => Wide22BDescribe.Allows(name, OrgACompat.O.Createable) && SecurityRuntime.Can(name, AccessOp.Create);
    public bool isUpdateable() => Wide22BDescribe.Allows(name, OrgACompat.O.Updateable) && SecurityRuntime.Can(name, AccessOp.Edit);
    public bool isDeletable() => Wide22BDescribe.Allows(name, OrgACompat.O.Deletable) && SecurityRuntime.Can(name, AccessOp.Delete);
    public bool isQueryable() => Wide22BDescribe.Queryable(name);
    public override string ToString() => name;
    public string getDescribeName() => name;
    public override bool Equals(object obj) => obj is SObjectType other && string.Equals(name, other.name, StringComparison.OrdinalIgnoreCase);
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(name ?? string.Empty);
    public static bool operator ==(SObjectType left, SObjectType right) => Equals(left, right);
    public static bool operator !=(SObjectType left, SObjectType right) => !Equals(left, right);
}

public class SObjectField
{
    private readonly DescribeFieldResult describe;
    public SObjectField(DescribeFieldResult describe) { this.describe = describe; }
    public DescribeFieldResult getDescribe() => describe;
    public override string ToString() => describe.getName();
}

public partial class DescribeSObjectResult
{
    public DescribeSObjectResult(SObjectType token, string name, string keyPrefix, FieldDef[] fields, ChildRelationshipDef[] children, bool isCustom)
    {
        this.token = token;
        objectName = name;
        prefix = keyPrefix;
        customFlag = isCustom;
        var fieldMap = new Map<string, SObjectField>(ProjectNamespace.Comparer);
        foreach (var field in fields)
        {
            fieldMap.put(field.Name, new SObjectField(new DescribeFieldResult(field, token)));
        }

        this.fields = new FieldMapView(fieldMap);
        this.children = new List<ChildRelationship>(children.Select(c => new ChildRelationship(c, token)));
    }

    private readonly SObjectType token;
    public string name => objectName;
    public string keyPrefix => prefix;
    public bool custom => customFlag;
    private readonly string objectName;
    private readonly string prefix;
    private readonly bool customFlag;
    public FieldMapView fields { get; }
    private readonly List<ChildRelationship> children;

    public string getName() => objectName;
    public string getLabel() => ObjectMetadata.For(name)?.Label ?? Org?.Label ?? StandardDescribe.Label(name);
    public bool isCustomSetting() => !string.IsNullOrWhiteSpace(SchemaCatalog.GetCustomSettingsType(name));
    public string getPluralLabel() => getLabelPlural();
    public string getKeyPrefix() => keyPrefix;
    public bool isCustom() => custom;
    public bool isDeletable() => Wide22BDescribe.Allows(name, OrgACompat.O.Deletable) && SecurityRuntime.Can(name, AccessOp.Delete);
    public bool isUpdateable() => Wide22BDescribe.Allows(name, OrgACompat.O.Updateable) && SecurityRuntime.Can(name, AccessOp.Edit);
    public bool isSearchable() => Wide22BDescribe.Flag(name, OrgACompat.O.Searchable) && !Wide6CCompat.Unsearchable(name) && !Wide16CDescribe.Unsearchable(name);
    public string getLabelPlural() => ObjectMetadata.For(name)?.PluralLabel ?? Org?.Plural ?? name + "s";
    public string getLocalName() => name;
    public bool isAccessible() => SecurityRuntime.Can(name, AccessOp.Read);
    public bool isCreateable() => Wide22BDescribe.Allows(name, OrgACompat.O.Createable) && SecurityRuntime.Can(name, AccessOp.Create);
    public bool isQueryable() => Wide22BDescribe.Queryable(name);
    public SObjectType getSObjectType() => token;
    public List<ChildRelationship> getChildRelationships() => new(children);

    internal void AddChildRelationship(ChildRelationshipDef child)
    {
        if (child == null || string.IsNullOrWhiteSpace(child.RelationshipName))
        {
            return;
        }

        foreach (var existing in children)
        {
            if (string.Equals(existing.getRelationshipName(), child.RelationshipName, StringComparison.OrdinalIgnoreCase)
                && string.Equals(existing.getChildSObject()?.ToString(), child.ChildObject, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        InsertChildRelationship(new ChildRelationship(child, token));
    }

    public List<RecordTypeInfo> getRecordTypeInfos()
    {
        var list = new List<RecordTypeInfo>();
        foreach (var info in Wide22BDescribe.RecordTypes(name))
        {
            list.add(new RecordTypeInfo(info));
        }

        return list;
    }

    public Map<string, RecordTypeInfo> getRecordTypeInfosByDeveloperName()
    {
        var map = new Map<string, RecordTypeInfo>(StringComparer.Ordinal);
        foreach (var info in Wide22BDescribe.RecordTypes(name))
        {
            map.put(info.DeveloperName, new RecordTypeInfo(info));
        }

        return map;
    }

    public Map<string, RecordTypeInfo> getRecordTypeInfosByName()
    {
        var map = new Map<string, RecordTypeInfo>(StringComparer.Ordinal);
        foreach (var info in Wide22BDescribe.RecordTypes(name))
        {
            map.put(info.Label, new RecordTypeInfo(info));
        }

        return map;
    }

    public Map<ID, RecordTypeInfo> getRecordTypeInfosById()
    {
        var map = new Map<ID, RecordTypeInfo>();
        foreach (var info in Wide22BDescribe.RecordTypes(name))
        {
            map.put(info.Id, new RecordTypeInfo(info));
        }

        return map;
    }
}

public class FieldMapView
{
    private readonly Map<string, SObjectField> map;
    public FieldMapView(Map<string, SObjectField> map) { this.map = map; }
    public Map<string, SObjectField> getMap() => map;

    private Map<string, SObjectField> userMap;
    private int userMapSource;
    // Salesforce returns lowercase keys and looks them up case-insensitively.
    public Map<string, SObjectField> UserMap()
    {
        if (userMap == null || userMapSource != map.Count)
        {
            userMapSource = map.Count;
            userMap = new Map<string, SObjectField>(ProjectNamespace.Comparer);
            foreach (var pair in map) if (!Wide16CDescribe.Hidden(pair.Value.getDescribe().getSObjectType()?.ToString(), pair.Key)) userMap.put(ProjectNamespace.Qualified(pair.Key).ToLowerInvariant(), pair.Value);
        }
        // Each call hands out its own copy.
        var copy = new Map<string, SObjectField>(ProjectNamespace.Comparer);
        foreach (var pair in userMap) copy[pair.Key] = pair.Value;
        return copy;
    }
}

public partial class DescribeFieldResult
{
    private readonly FieldDef field;
    private readonly SObjectType objectType;

    public DescribeFieldResult(FieldDef field, SObjectType objectType)
    {
        this.field = field;
        this.objectType = objectType;
    }

    public string getName() => field.Name;
    public DisplayType getType() => IsGeo && !SecurityRuntime.InEngine ? DisplayType.LOCATION : field.Type == DisplayType.STRING && field.Name == "Subject" && field.ObjectName is "Task" or "Event" ? DisplayType.COMBOBOX : field.Type;
    public bool isMasterDetail() => field.MasterDetail;
    public bool isAccessible() => SecurityRuntime.CanField(this, AccessOp.Read);
    public bool isCustom() => field.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || GeoParent != null;
    public string getRelationshipName()
    {
        if (!string.IsNullOrWhiteSpace(field.ReferenceTo)
            && field.Name != null
            && field.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
        {
            return field.Name.Substring(0, field.Name.Length - 3) + "__r";
        }

        return field.RelationshipName;
    }

    internal string MetadataRelationshipName() => field.RelationshipName;

    internal string MetadataReferenceTo() => field.ReferenceTo;
    public SObjectType getSObjectType() => objectType;
    public bool isGroupable() => Org is { } o ? o.Has(OrgACompat.F.Groupable) : Wide16CGroupable() ?? EngineisGroupable();
    public int getScale() => IsGeo ? 0 : GeoParent is { } geoParent ? geoParent.InternalScale : field.Scale == 0 && IsNumeric && Org is { } o ? o.Scale : InternalScale;
    public bool isCalculated() => !string.IsNullOrWhiteSpace(field.Formula) || IsRollup();
    public bool IsRollup() => !string.IsNullOrWhiteSpace(field.SummaryOperation);
    public string getCalculatedFormula() => field.Formula;
    public string getSummaryOperation() => field.SummaryOperation;
    public string getSummaryForeignKey() => field.SummaryForeignKey;
    public string getSummarizedField() => field.SummarizedField;
    public string getSummaryFilterField() => field.SummaryFilterField;
    public string getSummaryFilterOperation() => field.SummaryFilterOperation;
    public string getSummaryFilterValue() => field.SummaryFilterValue;
    public string getSummaryFilters() => field.SummaryFilters;
    public bool isFormulaTreatNullNumberAsZero() => field.TreatBlanksAsZero;
    public bool isNameField() => Org is { } o ? o.Has(OrgACompat.F.NameField) : IsPlainName || (field.ObjectName, field.Name) is ("Task" or "Event", "Subject") or ("Case", "CaseNumber") or ("Contract", "ContractNumber");
    private bool IsPlainName => string.Equals(this.field.Name, "Name", StringComparison.OrdinalIgnoreCase);
    public bool isDependentPicklist() => !string.IsNullOrWhiteSpace(field.ControllingField) || AddressKind == 2;
    public SObjectField getController()
    {
        if (!isDependentPicklist() || objectType == null)
        {
            return null;
        }

        if (StateCountryPicklists.Kind(field, out var prefix) == 2) return objectType.getDescribe().fields.getMap().get(prefix + (prefix.EndsWith("__") ? "CountryCode__s" : "CountryCode"));
        return objectType.getDescribe().fields.getMap().get(field.ControllingField);
    }

    public List<Schema.PicklistEntry> getPicklistValues()
    {
        if (AddressKind is > 0 and var kind) return StateCountryPicklists.Values(kind);
        var values = new List<Schema.PicklistEntry>();
        var field = Wide22BDescribe.Picklist(StandardValueSets.Apply(this.field));
        var picklistValues = field.PicklistValues ?? Array.Empty<string>();
        // Built-in picklists declared without values take them from the standard catalog.
        if (picklistValues.Length == 0 && field.Type is DisplayType.PICKLIST or DisplayType.MULTIPICKLIST && field.ObjectName != null && !field.ObjectName.Contains("__") && !isCustom())
            picklistValues = StandardCatalog.Get(field.ObjectName)?.Find(field.Name)?.Picklist ?? picklistValues;
        if (picklistValues.Length == 0 && field.Name == "TimeZoneSidKey" && field.ObjectName is "User" or "Organization" or "BusinessHours") picklistValues = Wide6EZones.All;
        var dependent = isDependentPicklist();
        for (var i = 0; i < picklistValues.Length; i++)
        {
            var active = field.PicklistActive == null || i >= field.PicklistActive.Length || field.PicklistActive[i];
            if (!active)
            {
                continue;
            }

            var value = picklistValues[i];
            var label = field.PicklistLabels != null && i < field.PicklistLabels.Length && !string.IsNullOrWhiteSpace(field.PicklistLabels[i])
                ? field.PicklistLabels[i]
                : value;
            var isDefault = !string.IsNullOrWhiteSpace(field.PicklistDefault)
                && string.Equals(value, field.PicklistDefault, StringComparison.OrdinalIgnoreCase);
            var validFor = dependent ? DependentPicklistRuntime.EncodeValidFor(ValidForIndexes(value, i), ControllerIndexCount()) : null;
            values.add(new Schema.PicklistEntry(value, label, true, isDefault, validFor));
        }

        return values;
    }

    internal int ControllerIndexCount()
    {
        var controller = getController()?.getDescribe();
        if (controller == null)
        {
            return 0;
        }

        if (controller.getType() == DisplayType.BOOLEAN)
        {
            return 2;
        }

        return controller.getPicklistValues().size();
    }

    internal Map<string, int> ControllerValueIndexes()
    {
        var indexes = new Map<string, int>();
        var controller = getController()?.getDescribe();
        if (controller == null)
        {
            return indexes;
        }

        if (controller.getType() == DisplayType.BOOLEAN)
        {
            indexes.put("false", 0);
            indexes.put("true", 1);
            return indexes;
        }

        var entries = controller.getPicklistValues();
        for (var i = 0; i < entries.size(); i++)
        {
            indexes.put(entries[i].getValue(), i);
        }

        return indexes;
    }

    internal List<int> ValidForIndexes(string dependentValue)
    {
        if (AddressKind == 2) return StateCountryPicklists.ValidFor(dependentValue);
        var picklistValues = field.PicklistValues ?? Array.Empty<string>();
        for (var i = 0; i < picklistValues.Length; i++)
        {
            if (string.Equals(picklistValues[i], dependentValue, StringComparison.OrdinalIgnoreCase))
            {
                return ValidForIndexes(dependentValue, i);
            }
        }

        return new List<int>();
    }

    private List<int> ValidForIndexes(string dependentValue, int picklistIndex)
    {
        var indexes = new List<int>();
        if (!isDependentPicklist())
        {
            return indexes;
        }

        var encoded = field.PicklistDependencyControllers != null && picklistIndex < field.PicklistDependencyControllers.Length
            ? field.PicklistDependencyControllers[picklistIndex]
            : null;
        if (string.IsNullOrEmpty(encoded))
        {
            return indexes;
        }

        var controller = getController()?.getDescribe();
        foreach (var controllingValue in encoded.Split('\u001f', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var index = ControllerIndex(controller, controllingValue);
            if (index >= 0 && !indexes.contains(index))
            {
                indexes.add(index);
            }
        }

        indexes.Sort();
        return indexes;
    }

    private static int ControllerIndex(DescribeFieldResult controller, string controllingValue)
    {
        if (controller == null || string.IsNullOrWhiteSpace(controllingValue))
        {
            return -1;
        }

        if (controller.getType() == DisplayType.BOOLEAN)
        {
            if (string.Equals(controllingValue, "unchecked", StringComparison.OrdinalIgnoreCase)
                || string.Equals(controllingValue, "false", StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            if (string.Equals(controllingValue, "checked", StringComparison.OrdinalIgnoreCase)
                || string.Equals(controllingValue, "true", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            return -1;
        }

        var entries = controller.getPicklistValues();
        for (var i = 0; i < entries.size(); i++)
        {
            if (string.Equals(entries[i].getValue(), controllingValue, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    public List<SObjectType> getReferenceTo()
    {
        var list = new List<SObjectType>();
        if (field.Name == "TargetObjectId" && field.ObjectName is "ProcessInstance" or "ProcessInstanceHistory")
        {
            foreach (var name in SchemaCatalog.ApprovalTargetNames()) list.add(SchemaCatalog.GetReferenced(name));
            return list;
        }

        if (!string.IsNullOrEmpty(field.ReferenceTo))
        {
            foreach (var name in field.ReferenceTo.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                list.add(SchemaCatalog.GetType(name));
            }
        }

        return list;
    }
}

public partial class ChildRelationship
{
    private readonly ChildRelationshipDef def;
    private readonly string owner;
    public ChildRelationship(ChildRelationshipDef def, SObjectType parent) { this.def = def; owner = parent?.ToString(); }
    public string getRelationshipName() => def.RelationshipName;
    public SObjectType getChildSObject() => SchemaCatalog.GetReferenced(def.ChildObject);
    public SObjectField getField() => getChildSObject().getDescribe().fields.getMap().get(def.FieldName);
}

public partial class RecordTypeInfo
{
    private readonly RecordTypeDef info;

    public RecordTypeInfo() : this(RecordTypeCatalog.InfosFor("Account")[0]) { }

    public RecordTypeInfo(RecordTypeDef info)
    {
        this.info = info ?? RecordTypeCatalog.InfosFor("Account")[0];
    }

    public string getName() => info.Label;

    public string MxName() => getName();
    public string getDeveloperName() => info.DeveloperName;
    public bool isMaster() => info.Master;
    public bool isActive() => info.Active;
    public bool isAvailable() => RecordTypeCatalog.IsAvailable(info);
    public bool isDefaultRecordTypeMapping() => RecordTypeCatalog.IsDefaultRecordTypeMapping(info);
    public ID getRecordTypeId() => info.Id;
}

public static class SchemaDescribe
{
    public static Map<string, SObjectType> getGlobalDescribe() => SchemaCatalog.GlobalDescribe();
}
