namespace Apex.System;

public partial class Schema
{
    public class FieldSet
    {
        public string name { get; set; }
        public string label { get; set; }
        public string description { get; set; }
        public string nameSpace { get; set; }
        public List<FieldSetMember> fields { get; set; } = new();
        internal string Owner;

        public string getName() => name;
        public string getLabel() => label;
        public string getDescription() => description;
        public string getNameSpace() => nameSpace;
        public string getNamespace() => nameSpace;
        public SObjectType getSObjectType() => SchemaCatalog.GetType(Owner);
        public List<FieldSetMember> getFields() => fields;
        public SObjectType sObjectType => getSObjectType();
    }

    public class FieldSetMember
    {
        public string fieldPath { get; set; }
        public string label { get; set; }
        public bool required { get; set; }
        public bool dbRequired { get; set; }
        public DisplayType type { get; set; }
        internal SObjectField Token;

        public string getFieldPath() => fieldPath;
        public string getLabel() => label;
        public bool getRequired() => required;
        public bool getDBRequired() => dbRequired;
        public bool getDbRequired() => dbRequired;
        public DisplayType getType() => type;
        public SObjectField getSObjectField() => Token;
        public SObjectField sObjectField => Token;
    }
}

public class FieldSetMapView
{
    private readonly string owner;
    internal FieldSetMapView(string owner) { this.owner = owner; }
    public Map<string, Schema.FieldSet> getMap() => FieldSetCatalog.For(owner);
}

public static class FieldSetCatalog
{
    private sealed record Entry(string Name, string Label, string Description, string[] Paths, bool[] Required);
    private static readonly Dictionary<string, global::System.Collections.Generic.List<Entry>> Sets = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string owner, string name, string label, string description, string[] paths, bool[] required)
    {
        if (!Sets.TryGetValue(owner, out var list)) Sets[owner] = list = new();
        list.RemoveAll(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
        list.Add(new Entry(name, label ?? name, description, paths, required));
    }

    internal static Map<string, Schema.FieldSet> For(string owner)
    {
        Limits.RecordFieldSetDescribe();
        var map = new Map<string, Schema.FieldSet>(StringComparer.OrdinalIgnoreCase);
        if (owner == null || !Sets.TryGetValue(owner, out var list)) return map;
        foreach (var entry in list)
        {
            var set = new Schema.FieldSet { name = entry.Name, label = entry.Label, description = entry.Description, Owner = owner };
            for (var i = 0; i < entry.Paths.Length; i++) set.fields.add(Member(owner, entry.Paths[i], entry.Required[i]));
            map.put(entry.Name, set);
        }

        return map;
    }

    private static Schema.FieldSetMember Member(string owner, string path, bool required)
    {
        var parts = path.Split('.');
        var type = SchemaCatalog.GetType(owner);
        for (var i = 0; i < parts.Length - 1 && type != null; i++)
        {
            var hop = type.fields.getMap().Values.Select(f => f.getDescribe())
                .FirstOrDefault(f => string.Equals(f.getRelationshipName(), parts[i], StringComparison.OrdinalIgnoreCase));
            if (hop != null) parts[i] = hop.getRelationshipName();
            type = hop?.getReferenceTo().FirstOrDefault();
        }

        var token = type?.fields.getMap().get(parts[^1]);
        var field = token?.getDescribe();
        if (field != null) parts[^1] = field.getName();
        return new Schema.FieldSetMember
        {
            fieldPath = string.Join(".", parts),
            label = field?.getLabel() ?? parts[^1],
            required = required,
            dbRequired = field != null && !field.isNillable() && field.getType() != DisplayType.BOOLEAN,
            type = field?.getType() ?? DisplayType.STRING,
            Token = token
        };
    }
}

public partial class DescribeSObjectResult
{
    private static readonly string[] Associations = { "ChangeEvent", "History", "Share", "Feed", "OwnerSharingRule", "TeamMember", "TeamRole", "TeamTemplate", "TeamTemplateMember", "TeamTemplateRecord", "Localization", "Tag", "DataCategorySelection" };

    public FieldSetMapView fieldSets => new(name);
    public FieldSetMapView FieldSets => fieldSets;
    public bool isUndeletable() => !name.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) && !name.EndsWith("__e", StringComparison.OrdinalIgnoreCase);
    public bool isMergeable() => name is "Account" or "Contact" or "Lead" or "Case" or "Individual" or "PersonAccount";
    public bool isFeedEnabled() => false;
    public bool isDeprecatedAndHidden() => false;
    public bool isMruEnabled() => false;
    public bool hasSubtypes() => false;
    public bool isSubtype() => false;
    public string getAssociateEntityType() => Associate()?.Kind;
    public string getAssociateParentEntity() => Associate()?.Parent;

    private (string Kind, string Parent)? Associate()
    {
        if (name == null) return null;
        foreach (var kind in Associations)
        {
            if (name.EndsWith("__" + kind, StringComparison.OrdinalIgnoreCase)) return (kind, name.Substring(0, name.Length - kind.Length) + "c");
            if (!name.EndsWith(kind, StringComparison.Ordinal)) continue;
            var parent = name.Substring(0, name.Length - kind.Length);
            if (parent == "OpportunityField") parent = "Opportunity";
            if (parent == "Cases") parent = "Case";
            if (SchemaCatalog.Contains(parent)) return (kind, parent);
        }

        return null;
    }
}

public partial class SObjectType
{
    public FieldSetMapView fieldSets => describe.fieldSets;
    public FieldSetMapView FieldSets => describe.fieldSets;
    public bool isUndeletable() => describe.isUndeletable();
    public bool isMergeable() => describe.isMergeable();
    public bool isFeedEnabled() => describe.isFeedEnabled();
    public bool isDeprecatedAndHidden() => describe.isDeprecatedAndHidden();
    public bool isMruEnabled() => describe.isMruEnabled();
    public bool hasSubtypes() => describe.hasSubtypes();
    public bool isSubtype() => describe.isSubtype();
    public string getAssociateEntityType() => describe.getAssociateEntityType();
    public string getAssociateParentEntity() => describe.getAssociateParentEntity();

    public SObject newSObject(ID recordTypeId, bool loadDefaults)
    {
        var record = newSObject();
        if (recordTypeId != null) record.RecordTypeId = recordTypeId;
        if (!loadDefaults) return record;
        foreach (var token in describe.fields.getMap().Values)
        {
            var field = token.getDescribe();
            if (!field.isDefaultedOnCreate()) continue;
            var value = FieldDefaults.Evaluate(field, record) ?? (field.getType() == DisplayType.BOOLEAN ? false : null);
            if (value != null) record.put(field.getName(), value);
        }

        return record;
    }
}
