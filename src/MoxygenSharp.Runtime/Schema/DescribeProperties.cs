namespace Apex.System;

// Property spellings of the describe accessors.

public partial class DescribeSObjectResult
{
    public string label => getLabel();
    public bool customSetting => isCustomSetting();
    public bool deletable => isDeletable();
    public bool updateable => isUpdateable();
    public bool searchable => isSearchable();
    public string labelPlural => getLabelPlural();
    public string localName => getLocalName();
    public bool accessible => isAccessible();
    public bool createable => isCreateable();
    public bool queryable => isQueryable();
    public SObjectType sObjectType => getSObjectType();
    public List<ChildRelationship> childRelationships => getChildRelationships();
    public List<RecordTypeInfo> recordTypeInfos => getRecordTypeInfos();
    public Map<string, RecordTypeInfo> recordTypeInfosByDeveloperName => getRecordTypeInfosByDeveloperName();
    public Map<string, RecordTypeInfo> recordTypeInfosByName => getRecordTypeInfosByName();
    public Map<ID, RecordTypeInfo> recordTypeInfosById => getRecordTypeInfosById();
    public bool feedEnabled => isFeedEnabled();
    public bool deprecatedAndHidden => isDeprecatedAndHidden();
    public bool mruEnabled => isMruEnabled();
    public bool subtype => isSubtype();
    public string associateEntityType => getAssociateEntityType();
    public string associateParentEntity => getAssociateParentEntity();
    public bool undeletable => isUndeletable();
    public bool mergeable => isMergeable();
}

public partial class DescribeFieldResult
{
    public string name => getName();
    public DisplayType type => getType();
    public bool accessible => isAccessible();
    public bool custom => isCustom();
    public string relationshipName => getRelationshipName();
    public SObjectType sObjectType => getSObjectType();
    public bool groupable => isGroupable();
    public int scale => getScale();
    public bool calculated => isCalculated();
    public string calculatedFormula => getCalculatedFormula();
    public bool nameField => isNameField();
    public bool dependentPicklist => isDependentPicklist();
    public SObjectField controller => getController();
    public List<Schema.PicklistEntry> picklistValues => getPicklistValues();
    public List<SObjectType> referenceTo => getReferenceTo();
    public string label => getLabel();
    public string localName => getLocalName();
    public SObjectField sObjectField => getSObjectField();
    public bool nillable => isNillable();
    public bool createable => isCreateable();
    public bool updateable => isUpdateable();
    public bool filterable => isFilterable();
    public bool sortable => isSortable();
    public bool aggregatable => isAggregatable();
    public int length => getLength();
    public int byteLength => getByteLength();
    public int precision => getPrecision();
    public int digits => getDigits();
    public SoapType soapType => getSoapType();
    public bool autoNumber => isAutoNumber();
    public bool unique => isUnique();
    public bool caseSensitive => isCaseSensitive();
    public bool externalID => isExternalID();
    public bool idLookup => isIdLookup();
    public bool restrictedPicklist => isRestrictedPicklist();
    public string inlineHelpText => getInlineHelpText();
    public object defaultValue => getDefaultValue();
    public string defaultValueFormula => getDefaultValueFormula();
    public bool defaultedOnCreate => isDefaultedOnCreate();
    public bool htmlFormatted => isHtmlFormatted();
    public bool encrypted => isEncrypted();
    public bool cascadeDelete => isCascadeDelete();
    public bool restrictedDelete => isRestrictedDelete();
    public int? relationshipOrder => getRelationshipOrder();
    public bool writeRequiresMasterRead => isWriteRequiresMasterRead();
    public bool namePointing => isNamePointing();
    public bool permissionable => isPermissionable();
    public bool deprecatedAndHidden => isDeprecatedAndHidden();
    public bool highScaleNumber => isHighScaleNumber();
    public bool aiPredictionField => isAiPredictionField();
    public bool searchPrefilterable => isSearchPrefilterable();
    public string compoundFieldName => getCompoundFieldName();
    public string referenceTargetField => getReferenceTargetField();
}

public partial class ChildRelationship
{
    public string relationshipName => getRelationshipName();
    public SObjectType childSObject => getChildSObject();
    public SObjectField field => getField();
    public bool cascadeDelete => isCascadeDelete();
    public bool restrictedDelete => isRestrictedDelete();
    public bool deprecatedAndHidden => isDeprecatedAndHidden();
}

public partial class RecordTypeInfo
{
    public string name => getName();
    public string developerName => getDeveloperName();
    public bool master => isMaster();
    public bool active => isActive();
    public bool available => isAvailable();
    public bool defaultRecordTypeMapping => isDefaultRecordTypeMapping();
    public ID recordTypeId => getRecordTypeId();
}
