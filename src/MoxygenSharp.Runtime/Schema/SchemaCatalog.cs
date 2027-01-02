using Apex.SObjects;
using Apex.System;

namespace Apex.System;

public static partial class SchemaCatalog
{
    private static readonly Dictionary<string, SObjectType> Types = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> PrefixToName = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Func<SObject>> Factories = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> CustomSettingsTypes = new(StringComparer.OrdinalIgnoreCase);
    private static int customPrefixCount;

    static SchemaCatalog()
    {
        RegisterStandard("Account", "001", AccountFields(), AccountChildren());
        RegisterStandard("Contact", "003", ContactFields(), ContactChildren());
        RegisterStandard("Opportunity", "006", OpportunityFields(), OpportunityChildren());
        RegisterStandard("Lead", "00Q", LeadFields(), LeadChildren());
        RegisterStandard("Case", "500", CaseFields(), CaseChildren());
        RegisterStandard("User", "005", UserFields(), UserChildren());
        RegisterStandard("Organization", "00D", OrganizationFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Task", "00T", ActivityFields("Task"), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Event", "00U", ActivityFields("Event"), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Campaign", "701", NameFields(), CampaignChildren());
        RegisterStandard("Product2", "01t", ProductFields(), ProductChildren());
        RegisterStandard("Pricebook2", "01s", PricebookFields(), PricebookChildren());
        RegisterStandard("PricebookEntry", "01u", PricebookEntryFields(), PricebookEntryChildren());
        RegisterStandard("OpportunityLineItem", "00k", OpportunityLineItemFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ContentDocumentLink", "06A", ContentDocumentLinkFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Order", "801", OrderFields(), OrderChildren());
        RegisterStandard("OrderItem", "802", OrderItemFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("CaseComment", "00a", CaseCommentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Note", "002", NoteFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("FeedItem", "0D5", FeedItemFields(), FeedItemChildren());
        RegisterStandard("Asset", "02i", AssetFields(), AssetChildren());
        RegisterStandard("Contract", "800", ContractFields(), ContractChildren());
        RegisterStandard("RecordType", "012", RecordTypeFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Profile", "00e", ProfileFields(), ProfileChildren());
        RegisterStandard("UserRole", "00E", UserRoleFields(), UserRoleChildren());
        RegisterStandard("CampaignMember", "00v", CampaignMemberFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("CampaignMemberStatus", "01Y", CampaignMemberStatusFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("OpportunityContactRole", "00K", OpportunityContactRoleFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("OpportunityTeamMember", "00q", OpportunityTeamMemberFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("OpportunityCompetitor", "00J", OpportunityCompetitorFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("OpportunityHistory", "008", OpportunityHistoryFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("AccountContactRelation", "07k", AccountContactRelationFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("AccountContactRole", "02Z", AccountContactRoleFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("AccountTeamMember", "01M", AccountTeamMemberFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("CaseContactRole", "03j", CaseContactRoleFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("CaseTeamMember", "0B4", CaseTeamMemberFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("GroupMember", "011", GroupMemberFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("PermissionSet", "0PS", PermissionSetFields(), PermissionSetChildren());
        RegisterStandard("PermissionSetAssignment", "0Pa", PermissionSetAssignmentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("CustomPermission", "0CP", CustomPermissionFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("SetupEntityAccess", "0J0", SetupEntityAccessFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("EmailMessage", "02s", EmailMessageFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("EmailTemplate", "00X", EmailTemplateFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Quote", "0Q0", QuoteFields(), QuoteChildren());
        RegisterStandard("QuoteLineItem", "0QL", QuoteLineItemFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("QuoteDocument", "0QD", QuoteDocumentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("FeedComment", "0D7", FeedCommentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Partner", "00I", PartnerFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("TaskRelation", "0RT", TaskRelationFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("EventRelation", "0RE", EventRelationFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Topic", "0TO", TopicFields(), TopicChildren());
        RegisterStandard("TopicAssignment", "0FT", TopicAssignmentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("WorkOrder", "0WO", WorkOrderFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Entitlement", "550", EntitlementFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Solution", "501", SolutionFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ServiceContract", "810", ServiceContractFields(), ServiceContractChildren());
        RegisterStandard("ContractLineItem", "811", ContractLineItemFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("AssetRelationship", "1AR", AssetRelationshipFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Document", "015", DocumentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Folder", "00l", FolderFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Group", "00G", GroupFields(), GroupChildren());
        RegisterStandard("StaticResource", "081", StaticResourceFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("QuickText", "574", QuickTextFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Attachment", "00P", AttachmentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ContentVersion", "068", ContentVersionFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ContentDocument", "069", ContentDocumentFields(), ContentDocumentChildren());
        RegisterStandard("AggregateResult", "000", NameFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Name", "000", PolymorphicNameFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ApexClass", "01p", ApexClassFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ApexTrigger", "01q", ApexTriggerFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ApexPage", "066", ApexPageFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("AsyncApexJob", "707", AsyncApexJobFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("CronJobDetail", "08a", CronJobDetailFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("CronTrigger", "08e", CronTriggerFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("UserLicense", "100", UserLicenseFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("BusinessHours", "01m", BusinessHoursFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Holiday", "0C0", HolidayFields(), Array.Empty<ChildRelationshipDef>());
        RegisterApprovalObjects();
        RegisterAssignmentRule();
        RegisterSecurityObjects();
        RegisterGeneratedSchema();
        RegisterFeatureLicenseFields();
        RegisterEntityParticle();
        AddCompoundAddresses();
        AddWide21BFields();
    }

    public static Map<string, SObjectType> GlobalDescribe()
    {
        var map = new Map<string, SObjectType>();
        foreach (var pair in Types)
        {
            if (Dormant.Count > 0 && Dormant.Contains(pair.Key)) continue;
            map.put(pair.Key, pair.Value);
        }

        return map;
    }

    public static bool Contains(string apiName) => (apiName = ProjectNamespace.Local(apiName)) != null && !string.IsNullOrWhiteSpace(apiName) && ((Types.ContainsKey(apiName) && Dormant.Count == 0) || Materialize(apiName));

    public static SObjectType GetType(string apiName)
    {
        if (string.IsNullOrWhiteSpace(apiName))
        {
            return null;
        }

        if (ProjectNamespace.Prefix != null) apiName = ProjectNamespace.Local(apiName);
        if (apiName is "LocationSObject" or "AddressSObject") apiName = apiName.Substring(0, apiName.Length - 7);
        if (Aliases.Count > 0 && Aliases.TryGetValue(apiName, out var aliased)) apiName = aliased;
        if (Types.TryGetValue(apiName, out var type))
        {
            if (Dormant.Count > 0) Wake(apiName);
            return type;
        }

        if (Materialize(apiName)) return Types[apiName];

        RegisterCustom(apiName);
        return Types[apiName];
    }

    private static readonly Dictionary<string, string> CanonicalNames = new(StringComparer.OrdinalIgnoreCase);

    // Types is append-only and keeps its first spelling of each key.
    private static string CanonicalName(string apiName)
    {
        if (apiName == null || !Types.ContainsKey(apiName)) return apiName;
        if (CanonicalNames.TryGetValue(apiName, out var known)) return known;
        if (CanonicalNames.Count < Types.Count)
            foreach (var key in Types.Keys) CanonicalNames.TryAdd(key, key);
        return CanonicalNames.TryGetValue(apiName, out known) ? known : apiName;
    }

    public static SObject NewSObject(string apiName)
    {
        if (ProjectNamespace.Prefix != null) apiName = ProjectNamespace.Local(apiName);
        if (Aliases.Count > 0 && apiName != null && Aliases.TryGetValue(apiName, out var aliased)) apiName = aliased;
        if (apiName != null && !Types.ContainsKey(apiName)) Materialize(apiName);
        var canonical = CanonicalName(apiName);
        if (Factories.TryGetValue(canonical, out var factory))
        {
            return factory();
        }

        return canonical switch
        {
            "Account" => new Account(),
            "Contact" => new Contact(),
            "Opportunity" => new Opportunity(),
            "Lead" => new Lead(),
            "Case" => new Case(),
            "User" => new User(),
            "Organization" => new Organization(),
            "Task" => new Task(),
            "Event" => new Event(),
            "Campaign" => new Campaign(),
            "Product2" => new Product2(),
            "Pricebook2" => new Pricebook2(),
            "PricebookEntry" => new PricebookEntry(),
            "OpportunityLineItem" => new OpportunityLineItem(),
            "ContentDocumentLink" => new ContentDocumentLink(),
            "Order" => new Order(),
            "OrderItem" => new OrderItem(),
            "CaseComment" => new CaseComment(),
            "Note" => new Note(),
            "FeedItem" => new FeedItem(),
            "Asset" => new Asset(),
            "Contract" => new Contract(),
            "RecordType" => new RecordType(),
            "Profile" => new Profile(),
            "UserRole" => new UserRole(),
            "CampaignMember" => new CampaignMember(),
            "CampaignMemberStatus" => new CampaignMemberStatus(),
            "OpportunityContactRole" => new OpportunityContactRole(),
            "OpportunityTeamMember" => new OpportunityTeamMember(),
            "OpportunityCompetitor" => new OpportunityCompetitor(),
            "OpportunityHistory" => new OpportunityHistory(),
            "AccountContactRelation" => new AccountContactRelation(),
            "AccountContactRole" => new AccountContactRole(),
            "AccountTeamMember" => new AccountTeamMember(),
            "CaseContactRole" => new CaseContactRole(),
            "CaseTeamMember" => new CaseTeamMember(),
            "GroupMember" => new GroupMember(),
            "PermissionSet" => new PermissionSet(),
            "PermissionSetAssignment" => new PermissionSetAssignment(),
            "CustomPermission" => new CustomPermission(),
            "SetupEntityAccess" => new SetupEntityAccess(),
            "EmailMessage" => new EmailMessage(),
            "EmailTemplate" => new EmailTemplate(),
            "Quote" => new Quote(),
            "QuoteLineItem" => new QuoteLineItem(),
            "QuoteDocument" => new QuoteDocument(),
            "FeedComment" => new FeedComment(),
            "Partner" => new Partner(),
            "TaskRelation" => new TaskRelation(),
            "EventRelation" => new EventRelation(),
            "Topic" => new Topic(),
            "TopicAssignment" => new TopicAssignment(),
            "WorkOrder" => new WorkOrder(),
            "Entitlement" => new Entitlement(),
            "Solution" => new Solution(),
            "ServiceContract" => new ServiceContract(),
            "ContractLineItem" => new ContractLineItem(),
            "AssetRelationship" => new AssetRelationship(),
            "Document" => new Document(),
            "Folder" => new Folder(),
            "Group" => new Group(),
            "StaticResource" => new StaticResource(),
            "Attachment" => new Attachment(),
            "ContentVersion" => new ContentVersion(),
            "ContentDocument" => new ContentDocument(),
            "QuickText" => new QuickText(),
            "ApexClass" => new ApexClass(),
            "ApexTrigger" => new ApexTrigger(),
            "ApexPage" => new ApexPage(),
            "AsyncApexJob" => new AsyncApexJob(),
            "CronJobDetail" => new CronJobDetail(),
            "CronTrigger" => new CronTrigger(),
            "UserLicense" => new UserLicense(),
            "BusinessHours" => new BusinessHours(),
            "Holiday" => new Holiday(),
            _ => new SObject(apiName)
        };
    }

    public static string GetCustomSettingsType(string apiName)
    {
        if (string.IsNullOrWhiteSpace(apiName))
        {
            return null;
        }

        return CustomSettingsTypes.TryGetValue(apiName, out var type) ? type : null;
    }

    public static bool IsHierarchyCustomSetting(string apiName) =>
        string.Equals(GetCustomSettingsType(apiName), "Hierarchy", StringComparison.OrdinalIgnoreCase);

    public static bool IsListCustomSetting(string apiName) =>
        string.Equals(GetCustomSettingsType(apiName), "List", StringComparison.OrdinalIgnoreCase);

    public static SObjectType TypeFromId(ID id)
    {
        var prefix = id?.ToString();
        if (prefix == null || prefix.Length < 3)
        {
            return null;
        }

        prefix = prefix.Substring(0, 3);
        return PrefixToName.TryGetValue(prefix, out var name) ? GetType(SharedOwner(prefix, name, id)) : GetType("Account");
    }

    public static void RegisterCustom(string apiName)
    {
        RegisterCustom(apiName, null, null, null);
    }

    public static void RegisterCustom(string apiName, string prefix, FieldDef[] extraFields, Func<SObject> factory)
    {
        RegisterCustom(apiName, prefix, extraFields, factory, null);
    }

    public static void RegisterCustom(string apiName, string prefix, FieldDef[] extraFields, Func<SObject> factory, string customSettingsType)
    {
        if (string.IsNullOrWhiteSpace(apiName))
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(customSettingsType))
        {
            CustomSettingsTypes[apiName] = customSettingsType.Trim();
        }

        if (factory != null)
        {
            Factories[apiName] = factory;
        }

        if (Types.ContainsKey(apiName) && extraFields == null && prefix == null)
        {
            return;
        }

        prefix ??= Types.TryGetValue(apiName, out var existing) ? existing.getDescribe().getKeyPrefix() : NextCustomPrefix();
        var fields = CommonFields(apiName).Concat(new[] { Field(apiName, "Name", DisplayType.STRING) });
        if (apiName.EndsWith("__e", StringComparison.OrdinalIgnoreCase))
            fields = fields.Concat(new[] { Field(apiName, "ReplayId", DisplayType.STRING), Field(apiName, "EventUuid", DisplayType.STRING) });
        if (apiName.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase))
            fields = fields.Concat(new[] { "DeveloperName", "MasterLabel", "Label", "QualifiedApiName", "NamespacePrefix", "Language" }.Select(n => Field(apiName, n, DisplayType.STRING)));
        if (extraFields != null)
        {
            fields = fields.Concat(extraFields);
        }

        Register(apiName, prefix, fields.GroupBy(field => field.Name, StringComparer.OrdinalIgnoreCase).Select(group => group.Last()).ToArray(), Array.Empty<ChildRelationshipDef>(), isCustom: true);
        LinkCustomChildRelationships();
        if (apiName.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
        {
            LinkApprovalChildren(apiName);
            if (string.IsNullOrEmpty(customSettingsType))
            {
                var describe = Types[apiName].getDescribe();
                describe.AddChildRelationship(new ChildRelationshipDef("Attachments", "Attachment", "ParentId"));
                describe.AddChildRelationship(new ChildRelationshipDef("Notes", "Note", "ParentId"));
                describe.AddChildRelationship(new ChildRelationshipDef("ContentDocumentLinks", "ContentDocumentLink", "LinkedEntityId"));
            }
        }
    }

    // Custom lookup and master-detail fields declare the child relationship name
    // in metadata. Salesforce describe returns that name with a trailing __r.
    private static void LinkCustomChildRelationships()
    {
        foreach (var childType in Types.Values.ToArray())
        {
            var childName = childType.ToString();
            var metadata = childName?.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) == true;
            if (string.IsNullOrWhiteSpace(childName) || (!metadata && !childName.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && !HasStandardCustomFields(childName)))
            {
                continue;
            }

            var fieldMap = childType.getDescribe()?.fields?.getMap();
            if (fieldMap == null)
            {
                continue;
            }

            foreach (var fieldName in fieldMap.keySet())
            {
                var field = fieldMap.get(fieldName)?.getDescribe();
                var relationshipName = ChildRelationshipName(fieldName, field);
                if (relationshipName == null)
                {
                    continue;
                }

                foreach (var parentName in (field.MetadataReferenceTo() ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (metadata && !parentName.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Types.TryGetValue(parentName, out var parentType))
                    {
                        continue;
                    }

                    parentType.getDescribe().AddChildRelationship(new ChildRelationshipDef(relationshipName, childName, field.getName()));
                }
            }
        }
    }

    private static string ChildRelationshipName(string fieldName, DescribeFieldResult field)
    {
        if (field == null || string.IsNullOrWhiteSpace(fieldName) || !fieldName.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var metadataName = field.MetadataRelationshipName();
        if (string.IsNullOrWhiteSpace(metadataName) || string.IsNullOrWhiteSpace(field.MetadataReferenceTo()))
        {
            return null;
        }

        return metadataName.EndsWith("__r", StringComparison.OrdinalIgnoreCase) ? metadataName : metadataName + "__r";
    }

    private static string NextCustomPrefix()
    {
        while (true)
        {
            var prefix = "a" + customPrefixCount.ToString("00");
            customPrefixCount++;
            if (!PrefixToName.ContainsKey(prefix))
            {
                return prefix;
            }
        }
    }

    private static void RegisterStandard(string name, string prefix, FieldDef[] fields, ChildRelationshipDef[] children)
    {
        Register(name, prefix, fields, children, isCustom: false);
    }

    private static void Register(string name, string prefix, FieldDef[] fields, ChildRelationshipDef[] children, bool isCustom)
    {
        var type = new SObjectType(name, prefix, fields, children, isCustom);
        Types[name] = type;
        PrefixToName[prefix] = name;
        RollupRuntime.Index(name, fields);
    }

    private static FieldDef[] CommonFields(string objectName) => new[]
    {
        Field(objectName, "Id", DisplayType.ID),
        Field(objectName, "OwnerId", DisplayType.REFERENCE, "Owner", "User"),
        Field(objectName, "RecordTypeId", DisplayType.REFERENCE, "RecordType", "RecordType"),
        Field(objectName, "CreatedDate", DisplayType.DATETIME),
        Field(objectName, "CreatedById", DisplayType.REFERENCE, "CreatedBy", "User"),
        Field(objectName, "LastModifiedDate", DisplayType.DATETIME),
        Field(objectName, "LastModifiedById", DisplayType.REFERENCE, "LastModifiedBy", "User"),
        Field(objectName, "SystemModstamp", DisplayType.DATETIME),
        Field(objectName, "IsDeleted", DisplayType.BOOLEAN)
    };

    private static FieldDef[] NameFields() => CommonFields("Name").Concat(new[] { Field("Name", "Name", DisplayType.STRING) }).ToArray();

    private static FieldDef[] ProductFields() => CommonFields("Product2").Concat(new[]
    {
        Field("Product2", "Name", DisplayType.STRING, nillable: false),
        Field("Product2", "ProductCode", DisplayType.STRING),
        Field("Product2", "IsActive", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] PricebookFields() => CommonFields("Pricebook2").Concat(new[]
    {
        Field("Pricebook2", "Name", DisplayType.STRING, nillable: false),
        Field("Pricebook2", "IsActive", DisplayType.BOOLEAN),
        Field("Pricebook2", "IsStandard", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] PricebookEntryFields() => CommonFields("PricebookEntry").Concat(new[]
    {
        Field("PricebookEntry", "Pricebook2Id", DisplayType.REFERENCE, "Pricebook2", "Pricebook2"),
        Field("PricebookEntry", "Product2Id", DisplayType.REFERENCE, "Product2", "Product2"),
        Field("PricebookEntry", "UnitPrice", DisplayType.CURRENCY),
        Field("PricebookEntry", "IsActive", DisplayType.BOOLEAN),
        Field("PricebookEntry", "UseStandardPrice", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] OpportunityLineItemFields() => CommonFields("OpportunityLineItem").Concat(new[]
    {
        Field("OpportunityLineItem", "OpportunityId", DisplayType.REFERENCE, "Opportunity", "Opportunity"),
        Field("OpportunityLineItem", "PricebookEntryId", DisplayType.REFERENCE, "PricebookEntry", "PricebookEntry"),
        Field("OpportunityLineItem", "Product2Id", DisplayType.REFERENCE, "Product2", "Product2"),
        Field("OpportunityLineItem", "Quantity", DisplayType.DOUBLE),
        Field("OpportunityLineItem", "UnitPrice", DisplayType.CURRENCY),
        Field("OpportunityLineItem", "TotalPrice", DisplayType.CURRENCY)
    }).ToArray();

    private static FieldDef[] ContentDocumentLinkFields() => CommonFields("ContentDocumentLink").Concat(new[]
    {
        Field("ContentDocumentLink", "ContentDocumentId", DisplayType.REFERENCE, "ContentDocument", "ContentDocument"),
        Field("ContentDocumentLink", "LinkedEntityId", DisplayType.REFERENCE, "LinkedEntity", "Account"),
        Field("ContentDocumentLink", "ShareType", DisplayType.PICKLIST),
        Field("ContentDocumentLink", "Visibility", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] PolymorphicNameFields() => CommonFields("Name").Concat(new[]
    {
        Field("Name", "Name", DisplayType.STRING),
        Field("Name", "FirstName", DisplayType.STRING),
        Field("Name", "LastName", DisplayType.STRING),
        Field("Name", "Type", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] GroupFields() => CommonFields("Group").Concat(new[]
    {
        Field("Group", "Name", DisplayType.STRING),
        Field("Group", "DeveloperName", DisplayType.STRING),
        Field("Group", "Type", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] StaticResourceFields() => CommonFields("StaticResource").Concat(new[]
    {
        Field("StaticResource", "Name", DisplayType.STRING),
        Field("StaticResource", "Body", DisplayType.BASE64),
        Field("StaticResource", "ContentType", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] AttachmentFields() => CommonFields("Attachment").Concat(new[]
    {
        Field("Attachment", "Name", DisplayType.STRING),
        Field("Attachment", "ParentId", DisplayType.REFERENCE, "Parent", "Account"),
        Field("Attachment", "Body", DisplayType.BASE64)
    }).ToArray();

    private static FieldDef[] ContentDocumentFields() => CommonFields("ContentDocument").Concat(new[]
    {
        Field("ContentDocument", "Title", DisplayType.STRING),
        Field("ContentDocument", "FileExtension", DisplayType.STRING),
        Field("ContentDocument", "LatestPublishedVersionId", DisplayType.REFERENCE, "LatestPublishedVersion", "ContentVersion")
    }).ToArray();

    private static FieldDef[] ContentVersionFields() => CommonFields("ContentVersion").Concat(new[]
    {
        Field("ContentVersion", "Title", DisplayType.STRING),
        Field("ContentVersion", "PathOnClient", DisplayType.STRING),
        Field("ContentVersion", "VersionData", DisplayType.BASE64)
    }).ToArray();

    private static FieldDef[] QuickTextFields() => CommonFields("QuickText").Concat(new[]
    {
        Field("QuickText", "Name", DisplayType.STRING),
        Field("QuickText", "Channel", DisplayType.MULTIPICKLIST) with { PicklistValues = new[] { "Email", "Portal", "Phone", "Internal", "Event", "Task", "Messaging", "CaseComment" } }
    }).ToArray();

    private static FieldDef[] AccountFields() => CommonFields("Account").Concat(new[]
    {
        Field("Account", "Name", DisplayType.STRING, nillable: false),
        Field("Account", "Type", DisplayType.PICKLIST),
        Field("Account", "Industry", DisplayType.PICKLIST) with { PicklistValues = new[] { "Agriculture", "Tech", "Finance" } },
        Field("Account", "Phone", DisplayType.PHONE),
        Field("Account", "Website", DisplayType.URL),
        Field("Account", "MasterRecordId", DisplayType.REFERENCE, "MasterRecord", "Account") with { Createable = false, Updateable = false },
        Field("Account", "ParentId", DisplayType.REFERENCE, "Parent", "Account"),
        Field("Account", "BillingCity", DisplayType.STRING),
        Field("Account", "BillingState", DisplayType.STRING),
        Field("Account", "BillingCountry", DisplayType.STRING),
        Field("Account", "Description", DisplayType.TEXTAREA),
        Field("Account", "AnnualRevenue", DisplayType.CURRENCY),
        Field("Account", "NumberOfEmployees", DisplayType.INTEGER),
        Field("Account", "ShippingCity", DisplayType.STRING),
        Field("Account", "AccountNumber", DisplayType.STRING),
        Field("Account", "Fax", DisplayType.PHONE)
    }).ToArray();

    private static ChildRelationshipDef[] AccountChildren() => new[]
    {
        new ChildRelationshipDef("Contacts", "Contact", "AccountId"),
        new ChildRelationshipDef("Opportunities", "Opportunity", "AccountId"),
        new ChildRelationshipDef("Cases", "Case", "AccountId"),
        new ChildRelationshipDef("Tasks", "Task", "WhatId"),
        new ChildRelationshipDef("Events", "Event", "WhatId"),
        new ChildRelationshipDef("ChildAccounts", "Account", "ParentId"),
        new ChildRelationshipDef("AccountContactRelations", "AccountContactRelation", "AccountId"),
        new ChildRelationshipDef("AccountContactRoles", "AccountContactRole", "AccountId"),
        new ChildRelationshipDef("Assets", "Asset", "AccountId"),
        new ChildRelationshipDef("Attachments", "Attachment", "ParentId"),
        new ChildRelationshipDef("ContentDocumentLinks", "ContentDocumentLink", "LinkedEntityId"),
        new ChildRelationshipDef("Contracts", "Contract", "AccountId"),
        new ChildRelationshipDef("Entitlements", "Entitlement", "AccountId"),
        new ChildRelationshipDef("Notes", "Note", "ParentId"),
        new ChildRelationshipDef("Orders", "Order", "AccountId"),
        new ChildRelationshipDef("ServiceContracts", "ServiceContract", "AccountId"),
        new ChildRelationshipDef("TopicAssignments", "TopicAssignment", "EntityId"),
        new ChildRelationshipDef("WorkOrders", "WorkOrder", "AccountId")
    };

    // Salesforce describe relationship names for standard parents besides Account.
    // Only register a relationship when the child object and lookup field already exist.
    private static ChildRelationshipDef[] ContactChildren() => new[]
    {
        new ChildRelationshipDef("Cases", "Case", "ContactId"),
        new ChildRelationshipDef("Tasks", "Task", "WhoId"),
        new ChildRelationshipDef("Events", "Event", "WhoId"),
        new ChildRelationshipDef("OpportunityContactRoles", "OpportunityContactRole", "ContactId"),
        new ChildRelationshipDef("AccountContactRelations", "AccountContactRelation", "ContactId"),
        new ChildRelationshipDef("AccountContactRoles", "AccountContactRole", "ContactId"),
        new ChildRelationshipDef("CaseContactRoles", "CaseContactRole", "ContactId"),
        new ChildRelationshipDef("CampaignMembers", "CampaignMember", "ContactId"),
        new ChildRelationshipDef("Assets", "Asset", "ContactId")
    };

    private static ChildRelationshipDef[] OpportunityChildren() => new[]
    {
        new ChildRelationshipDef("OpportunityLineItems", "OpportunityLineItem", "OpportunityId"),
        new ChildRelationshipDef("OpportunityContactRoles", "OpportunityContactRole", "OpportunityId"),
        new ChildRelationshipDef("OpportunityTeamMembers", "OpportunityTeamMember", "OpportunityId"),
        new ChildRelationshipDef("OpportunityCompetitors", "OpportunityCompetitor", "OpportunityId"),
        new ChildRelationshipDef("OpportunityHistories", "OpportunityHistory", "OpportunityId"),
        new ChildRelationshipDef("Quotes", "Quote", "OpportunityId"),
        new ChildRelationshipDef("Tasks", "Task", "WhatId"),
        new ChildRelationshipDef("Events", "Event", "WhatId"),
        new ChildRelationshipDef("Partners", "Partner", "OpportunityId")
    };

    private static ChildRelationshipDef[] LeadChildren() => new[]
    {
        new ChildRelationshipDef("CampaignMembers", "CampaignMember", "LeadId"),
        new ChildRelationshipDef("Tasks", "Task", "WhoId"),
        new ChildRelationshipDef("Events", "Event", "WhoId")
    };

    private static ChildRelationshipDef[] CaseChildren() => new[]
    {
        new ChildRelationshipDef("CaseComments", "CaseComment", "ParentId"),
        new ChildRelationshipDef("CaseContactRoles", "CaseContactRole", "CasesId"),
        new ChildRelationshipDef("TeamMembers", "CaseTeamMember", "ParentId"),
        new ChildRelationshipDef("Tasks", "Task", "WhatId"),
        new ChildRelationshipDef("Events", "Event", "WhatId"),
        new ChildRelationshipDef("EmailMessages", "EmailMessage", "ParentId")
    };

    private static ChildRelationshipDef[] UserChildren() => new[]
    {
        new ChildRelationshipDef("PermissionSetAssignments", "PermissionSetAssignment", "AssigneeId"),
        new ChildRelationshipDef("ManagedUsers", "User", "ManagerId")
    };

    private static ChildRelationshipDef[] CampaignChildren() => new[]
    {
        new ChildRelationshipDef("CampaignMembers", "CampaignMember", "CampaignId"),
        new ChildRelationshipDef("CampaignMemberStatuses", "CampaignMemberStatus", "CampaignId")
    };

    private static ChildRelationshipDef[] ProductChildren() => new[]
    {
        new ChildRelationshipDef("PricebookEntries", "PricebookEntry", "Product2Id"),
        new ChildRelationshipDef("Assets", "Asset", "Product2Id")
    };

    private static ChildRelationshipDef[] PricebookChildren() => new[]
    {
        new ChildRelationshipDef("PricebookEntries", "PricebookEntry", "Pricebook2Id"),
        new ChildRelationshipDef("Opportunities", "Opportunity", "Pricebook2Id"),
        new ChildRelationshipDef("Orders", "Order", "Pricebook2Id")
    };

    private static ChildRelationshipDef[] PricebookEntryChildren() => new[]
    {
        new ChildRelationshipDef("OpportunityLineItems", "OpportunityLineItem", "PricebookEntryId"),
        new ChildRelationshipDef("OrderItems", "OrderItem", "PricebookEntryId"),
        new ChildRelationshipDef("QuoteLineItems", "QuoteLineItem", "PricebookEntryId"),
        new ChildRelationshipDef("ContractLineItems", "ContractLineItem", "PricebookEntryId")
    };

    private static ChildRelationshipDef[] OrderChildren() => new[]
    {
        new ChildRelationshipDef("OrderItems", "OrderItem", "OrderId")
    };

    private static ChildRelationshipDef[] FeedItemChildren() => new[]
    {
        new ChildRelationshipDef("FeedComments", "FeedComment", "FeedItemId")
    };

    private static ChildRelationshipDef[] AssetChildren() => new[]
    {
        new ChildRelationshipDef("PrimaryAssets", "AssetRelationship", "AssetId"),
        new ChildRelationshipDef("RelatedAssets", "AssetRelationship", "RelatedAssetId")
    };

    private static ChildRelationshipDef[] ContractChildren() => new[]
    {
        new ChildRelationshipDef("Tasks", "Task", "WhatId"),
        new ChildRelationshipDef("Events", "Event", "WhatId")
    };

    private static ChildRelationshipDef[] ProfileChildren() => new[]
    {
        new ChildRelationshipDef("Users", "User", "ProfileId")
    };

    private static ChildRelationshipDef[] UserRoleChildren() => new[]
    {
        new ChildRelationshipDef("Users", "User", "UserRoleId")
    };

    private static ChildRelationshipDef[] PermissionSetChildren() => new[]
    {
        new ChildRelationshipDef("Assignments", "PermissionSetAssignment", "PermissionSetId"),
        new ChildRelationshipDef("SetupEntityAccessItems", "SetupEntityAccess", "ParentId")
    };

    private static ChildRelationshipDef[] QuoteChildren() => new[]
    {
        new ChildRelationshipDef("QuoteLineItems", "QuoteLineItem", "QuoteId"),
        new ChildRelationshipDef("QuoteDocuments", "QuoteDocument", "QuoteId")
    };

    private static ChildRelationshipDef[] TopicChildren() => new[]
    {
        new ChildRelationshipDef("TopicAssignments", "TopicAssignment", "TopicId")
    };

    private static ChildRelationshipDef[] ServiceContractChildren() => new[]
    {
        new ChildRelationshipDef("ContractLineItems", "ContractLineItem", "ServiceContractId")
    };

    private static ChildRelationshipDef[] ContentDocumentChildren() => new[]
    {
        new ChildRelationshipDef("ContentDocumentLinks", "ContentDocumentLink", "ContentDocumentId")
    };

    private static ChildRelationshipDef[] GroupChildren() => new[]
    {
        new ChildRelationshipDef("GroupMembers", "GroupMember", "GroupId")
    };

    private static FieldDef[] ContactFields() => CommonFields("Contact").Concat(new[]
    {
        Field("Contact", "LastName", DisplayType.STRING, nillable: false),
        Field("Contact", "FirstName", DisplayType.STRING),
        Field("Contact", "Name", DisplayType.STRING),
        Field("Contact", "Email", DisplayType.EMAIL),
        Field("Contact", "Phone", DisplayType.PHONE),
        Field("Contact", "MasterRecordId", DisplayType.REFERENCE, "MasterRecord", "Contact") with { Createable = false, Updateable = false },
        Field("Contact", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Contact", "Title", DisplayType.STRING),
        Field("Contact", "MailingCity", DisplayType.STRING),
        Field("Contact", "HasOptedOutOfEmail", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] OpportunityFields() => CommonFields("Opportunity").Concat(new[]
    {
        Field("Opportunity", "Name", DisplayType.STRING, nillable: false),
        Field("Opportunity", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Opportunity", "StageName", DisplayType.PICKLIST, nillable: false) with { PicklistValues = new[] { "Prospecting", "Qualification", "Needs Analysis", "Value Proposition", "Id. Decision Makers", "Perception Analysis", "Proposal/Price Quote", "Negotiation/Review", "Closed Won", "Closed Lost" } },
        Field("Opportunity", "CloseDate", DisplayType.DATE, nillable: false),
        Field("Opportunity", "Amount", DisplayType.CURRENCY),
        Field("Opportunity", "Probability", DisplayType.PERCENT),
        Field("Opportunity", "Pricebook2Id", DisplayType.REFERENCE, "Pricebook2", "Pricebook2")
    }).ToArray();

    private static FieldDef[] LeadFields() => CommonFields("Lead").Concat(new[]
    {
        Field("Lead", "LastName", DisplayType.STRING, nillable: false),
        Field("Lead", "FirstName", DisplayType.STRING),
        Field("Lead", "MasterRecordId", DisplayType.REFERENCE, "MasterRecord", "Lead") with { Createable = false, Updateable = false },
        Field("Lead", "Company", DisplayType.STRING, nillable: false),
        Field("Lead", "Status", DisplayType.PICKLIST),
        Field("Lead", "Email", DisplayType.EMAIL),
        Field("Lead", "Phone", DisplayType.PHONE),
        Field("Lead", "IsConverted", DisplayType.BOOLEAN),
        Field("Lead", "ConvertedAccountId", DisplayType.REFERENCE, "ConvertedAccount", "Account"),
        Field("Lead", "ConvertedContactId", DisplayType.REFERENCE, "ConvertedContact", "Contact"),
        Field("Lead", "ConvertedOpportunityId", DisplayType.REFERENCE, "ConvertedOpportunity", "Opportunity"),
        Field("Lead", "ConvertedDate", DisplayType.DATE),
        Field("Lead", "LastActivityDate", DisplayType.DATE),
        Field("Lead", "HasOptedOutOfEmail", DisplayType.BOOLEAN),
        Field("Lead", "Name", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] CaseFields() => CommonFields("Case").Where(field => field.Name != "OwnerId").Concat(new[]
    {
        Field("Case", "OwnerId", DisplayType.REFERENCE, "Owner", "User,Group"),
        Field("Case", "Subject", DisplayType.STRING),
        Field("Case", "Status", DisplayType.PICKLIST) with { PicklistValues = new[] { "New", "Working", "Escalated", "Closed" } },
        Field("Case", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Case", "ContactId", DisplayType.REFERENCE, "Contact", "Contact"),
        Field("Case", "Origin", DisplayType.PICKLIST),
        Field("Case", "CaseNumber", DisplayType.STRING),
        Field("Case", "ClosedDate", DisplayType.DATETIME),
        Field("Case", "Type", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] UserFields() => CommonFields("User").Concat(new[]
    {
        Field("User", "Name", DisplayType.STRING),
        Field("User", "Type", DisplayType.STRING),
        Field("User", "Username", DisplayType.STRING),
        Field("User", "LastName", DisplayType.STRING),
        Field("User", "FirstName", DisplayType.STRING),
        Field("User", "Email", DisplayType.EMAIL),
        Field("User", "Alias", DisplayType.STRING),
        Field("User", "IsActive", DisplayType.BOOLEAN),
        Field("User", "ProfileId", DisplayType.REFERENCE, "Profile", "Profile"),
        Field("User", "UserRoleId", DisplayType.REFERENCE, "UserRole", "UserRole"),
        Field("User", "ManagerId", DisplayType.REFERENCE, "Manager", "User"),
        Field("User", "TimeZoneSidKey", DisplayType.STRING),
        Field("User", "LocaleSidKey", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] OrganizationFields() => CommonFields("Organization").Concat(new[]
    {
        Field("Organization", "Name", DisplayType.STRING),
        Field("Organization", "FiscalYearStartMonth", DisplayType.INTEGER),
        Field("Organization", "UsesStartDateAsFiscalYearName", DisplayType.BOOLEAN),
        Field("Organization", "IsSandbox", DisplayType.BOOLEAN),
        Field("Organization", "LanguageLocaleKey", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] ActivityFields(string objectName) => CommonFields(objectName).Concat(new[]
    {
        Field(objectName, "Subject", DisplayType.STRING),
        Field(objectName, "Status", DisplayType.PICKLIST),
        Field(objectName, "WhatId", DisplayType.REFERENCE, "What", "Account,Opportunity,Case,Contact,Contract"),
        Field(objectName, "WhoId", DisplayType.REFERENCE, "Who", "Contact,Lead"),
        Field(objectName, "AccountId", DisplayType.REFERENCE, "Account", "Account") with { Createable = false, Updateable = false },
        Field(objectName, "CompletedDateTime", DisplayType.DATETIME),
        Field(objectName, "ActivityDate", DisplayType.DATE),
        Field(objectName, "Priority", DisplayType.PICKLIST),
        Field(objectName, "WhatName__c", DisplayType.STRING) with { Formula = "What.Name" },
        Field(objectName, "WhoName__c", DisplayType.STRING) with { Formula = "Who.Name" },
        Field(objectName, "WhoEmail__c", DisplayType.STRING) with { Formula = "Who.Email" },
        Field(objectName, "LowerWhatName__c", DisplayType.STRING) with { Formula = "what.name" },
        Field(objectName, "LowerWhoEmail__c", DisplayType.STRING) with { Formula = "who.email" },
        Field(objectName, "WhatAccountName__c", DisplayType.STRING) with { Formula = "What.Account.Name" },
        Field(objectName, "LowerWhatAccountName__c", DisplayType.STRING) with { Formula = "what.account.name" },
        Field(objectName, "WhatBillingCity__c", DisplayType.STRING) with { Formula = "What.BillingCity" },
        Field(objectName, "WhatAccountCity__c", DisplayType.STRING) with { Formula = "What.Account.BillingCity" },
        Field(objectName, "WhatOpportunityAmount__c", DisplayType.CURRENCY) with { Formula = "What.Opportunity.Amount", Scale = 2 },
        Field(objectName, "WhoContactEmail__c", DisplayType.STRING) with { Formula = "Who.Contact.Email" },
        Field(objectName, "WhoCompany__c", DisplayType.STRING) with { Formula = "Who.Company" },
        Field(objectName, "AccountName__c", DisplayType.STRING) with { Formula = "Account.Name" },
        Field(objectName, "AccountBillingCity__c", DisplayType.STRING) with { Formula = "Account.BillingCity" }
    }).ToArray();

    private static FieldDef[] OrderFields() => CommonFields("Order").Concat(new[]
    {
        Field("Order", "Name", DisplayType.STRING),
        Field("Order", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Order", "Status", DisplayType.PICKLIST),
        Field("Order", "EffectiveDate", DisplayType.DATE),
        Field("Order", "Pricebook2Id", DisplayType.REFERENCE, "Pricebook2", "Pricebook2")
    }).ToArray();

    private static FieldDef[] OrderItemFields() => CommonFields("OrderItem").Concat(new[]
    {
        Field("OrderItem", "OrderId", DisplayType.REFERENCE, "Order", "Order"),
        Field("OrderItem", "PricebookEntryId", DisplayType.REFERENCE, "PricebookEntry", "PricebookEntry"),
        Field("OrderItem", "Product2Id", DisplayType.REFERENCE, "Product2", "Product2"),
        Field("OrderItem", "Quantity", DisplayType.DOUBLE),
        Field("OrderItem", "UnitPrice", DisplayType.CURRENCY)
    }).ToArray();

    private static FieldDef[] CaseCommentFields() => CommonFields("CaseComment").Concat(new[]
    {
        Field("CaseComment", "ParentId", DisplayType.REFERENCE, "Parent", "Case"),
        Field("CaseComment", "CommentBody", DisplayType.TEXTAREA)
    }).ToArray();

    private static FieldDef[] NoteFields() => CommonFields("Note").Concat(new[]
    {
        Field("Note", "Title", DisplayType.STRING),
        Field("Note", "Body", DisplayType.TEXTAREA),
        Field("Note", "ParentId", DisplayType.REFERENCE, "Parent", "Account")
    }).ToArray();

    private static FieldDef[] FeedItemFields() => CommonFields("FeedItem").Concat(new[]
    {
        Field("FeedItem", "ParentId", DisplayType.REFERENCE, "Parent", "Account"),
        Field("FeedItem", "Body", DisplayType.TEXTAREA),
        Field("FeedItem", "Type", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] RecordTypeFields() => CommonFields("RecordType").Concat(new[]
    {
        Field("RecordType", "Name", DisplayType.STRING),
        Field("RecordType", "DeveloperName", DisplayType.STRING),
        Field("RecordType", "SobjectType", DisplayType.STRING),
        Field("RecordType", "IsActive", DisplayType.BOOLEAN),
        Field("RecordType", "Description", DisplayType.STRING),
        Field("RecordType", "NamespacePrefix", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] AssetFields() => CommonFields("Asset").Concat(new[]
    {
        Field("Asset", "Name", DisplayType.STRING, nillable: false),
        Field("Asset", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Asset", "ContactId", DisplayType.REFERENCE, "Contact", "Contact"),
        Field("Asset", "Product2Id", DisplayType.REFERENCE, "Product2", "Product2"),
        Field("Asset", "Status", DisplayType.PICKLIST),
        Field("Asset", "SerialNumber", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] ContractFields() => CommonFields("Contract").Concat(new[]
    {
        Field("Contract", "Name", DisplayType.STRING),
        Field("Contract", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Contract", "Status", DisplayType.PICKLIST),
        Field("Contract", "StartDate", DisplayType.DATE),
        Field("Contract", "ContractTerm", DisplayType.INTEGER)
    }).ToArray();

    private static FieldDef[] ProfileFields() => CommonFields("Profile").Concat(new[]
    {
        Field("Profile", "Name", DisplayType.STRING),
        Field("Profile", "DeveloperName", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] UserRoleFields() => CommonFields("UserRole").Concat(new[]
    {
        Field("UserRole", "Name", DisplayType.STRING),
        Field("UserRole", "DeveloperName", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] CampaignMemberFields() => CommonFields("CampaignMember").Concat(new[]
    {
        Field("CampaignMember", "CampaignId", DisplayType.REFERENCE, "Campaign", "Campaign"),
        Field("CampaignMember", "LeadId", DisplayType.REFERENCE, "Lead", "Lead"),
        Field("CampaignMember", "ContactId", DisplayType.REFERENCE, "Contact", "Contact"),
        Field("CampaignMember", "Status", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] CampaignMemberStatusFields() => CommonFields("CampaignMemberStatus").Concat(new[]
    {
        Field("CampaignMemberStatus", "CampaignId", DisplayType.REFERENCE, "Campaign", "Campaign"),
        Field("CampaignMemberStatus", "Label", DisplayType.STRING),
        Field("CampaignMemberStatus", "IsDefault", DisplayType.BOOLEAN),
        Field("CampaignMemberStatus", "HasResponded", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] OpportunityContactRoleFields() => CommonFields("OpportunityContactRole").Concat(new[]
    {
        Field("OpportunityContactRole", "OpportunityId", DisplayType.REFERENCE, "Opportunity", "Opportunity"),
        Field("OpportunityContactRole", "ContactId", DisplayType.REFERENCE, "Contact", "Contact"),
        Field("OpportunityContactRole", "Role", DisplayType.PICKLIST) with { PicklistValues = new[] { "Business User", "Decision Maker", "Economic Buyer", "Economic Decision Maker", "Evaluator", "Executive Sponsor", "Influencer", "Technical Buyer", "Other" } },
        Field("OpportunityContactRole", "IsPrimary", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] OpportunityTeamMemberFields() => CommonFields("OpportunityTeamMember").Concat(new[]
    {
        Field("OpportunityTeamMember", "OpportunityId", DisplayType.REFERENCE, "Opportunity", "Opportunity"),
        Field("OpportunityTeamMember", "UserId", DisplayType.REFERENCE, "User", "User"),
        Field("OpportunityTeamMember", "TeamMemberRole", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] OpportunityCompetitorFields() => CommonFields("OpportunityCompetitor").Concat(new[]
    {
        Field("OpportunityCompetitor", "OpportunityId", DisplayType.REFERENCE, "Opportunity", "Opportunity"),
        Field("OpportunityCompetitor", "CompetitorName", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] OpportunityHistoryFields() => CommonFields("OpportunityHistory").Concat(new[]
    {
        Field("OpportunityHistory", "OpportunityId", DisplayType.REFERENCE, "Opportunity", "Opportunity"),
        Field("OpportunityHistory", "StageName", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] AccountContactRelationFields() => CommonFields("AccountContactRelation").Concat(new[]
    {
        Field("AccountContactRelation", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("AccountContactRelation", "ContactId", DisplayType.REFERENCE, "Contact", "Contact"),
        Field("AccountContactRelation", "Roles", DisplayType.MULTIPICKLIST),
        Field("AccountContactRelation", "IsDirect", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] AccountContactRoleFields() => CommonFields("AccountContactRole").Concat(new[]
    {
        Field("AccountContactRole", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("AccountContactRole", "ContactId", DisplayType.REFERENCE, "Contact", "Contact"),
        Field("AccountContactRole", "Role", DisplayType.PICKLIST),
        Field("AccountContactRole", "IsPrimary", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] AccountTeamMemberFields() => CommonFields("AccountTeamMember").Concat(new[]
    {
        Field("AccountTeamMember", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("AccountTeamMember", "UserId", DisplayType.REFERENCE, "User", "User"),
        Field("AccountTeamMember", "TeamMemberRole", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] CaseContactRoleFields() => CommonFields("CaseContactRole").Concat(new[]
    {
        Field("CaseContactRole", "CasesId", DisplayType.REFERENCE, "Cases", "Case"),
        Field("CaseContactRole", "ContactId", DisplayType.REFERENCE, "Contact", "Contact"),
        Field("CaseContactRole", "Role", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] CaseTeamMemberFields() => CommonFields("CaseTeamMember").Concat(new[]
    {
        Field("CaseTeamMember", "ParentId", DisplayType.REFERENCE, "Parent", "Case"),
        Field("CaseTeamMember", "MemberId", DisplayType.REFERENCE, "Member", "User"),
        Field("CaseTeamMember", "TeamRoleId", DisplayType.REFERENCE, "TeamRole", "CaseTeamRole")
    }).ToArray();

    private static FieldDef[] GroupMemberFields() => CommonFields("GroupMember").Concat(new[]
    {
        Field("GroupMember", "GroupId", DisplayType.REFERENCE, "Group", "Group"),
        Field("GroupMember", "UserOrGroupId", DisplayType.REFERENCE, "UserOrGroup", "User,Group")
    }).ToArray();

    private static FieldDef[] PermissionSetFields() => CommonFields("PermissionSet").Concat(new[]
    {
        Field("PermissionSet", "Name", DisplayType.STRING),
        Field("PermissionSet", "Label", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] PermissionSetAssignmentFields() => CommonFields("PermissionSetAssignment").Concat(new[]
    {
        Field("PermissionSetAssignment", "AssigneeId", DisplayType.REFERENCE, "Assignee", "User"),
        Field("PermissionSetAssignment", "PermissionSetId", DisplayType.REFERENCE, "PermissionSet", "PermissionSet")
    }).ToArray();

    private static FieldDef[] CustomPermissionFields() => SetupFields("CustomPermission").Concat(new[]
    {
        Field("CustomPermission", "DeveloperName", DisplayType.STRING, nillable: false),
        Field("CustomPermission", "MasterLabel", DisplayType.STRING, nillable: false),
        Field("CustomPermission", "Label", DisplayType.STRING),
        Field("CustomPermission", "Description", DisplayType.TEXTAREA),
        Field("CustomPermission", "NamespacePrefix", DisplayType.STRING),
        Field("CustomPermission", "IsDeleted", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] SetupEntityAccessFields() => SetupFields("SetupEntityAccess").Concat(new[]
    {
        Field("SetupEntityAccess", "ParentId", DisplayType.REFERENCE, "Parent", "PermissionSet", nillable: false),
        Field("SetupEntityAccess", "SetupEntityId", DisplayType.REFERENCE, "SetupEntity", "ApexClass,ApexPage,CustomPermission", nillable: false),
        Field("SetupEntityAccess", "SetupEntityType", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] EmailMessageFields() => CommonFields("EmailMessage").Concat(new[]
    {
        Field("EmailMessage", "Subject", DisplayType.STRING),
        Field("EmailMessage", "Status", DisplayType.PICKLIST),
        Field("EmailMessage", "ParentId", DisplayType.REFERENCE, "Parent", "Case"),
        Field("EmailMessage", "FromAddress", DisplayType.EMAIL),
        Field("EmailMessage", "ToAddress", DisplayType.STRING),
        Field("EmailMessage", "TextBody", DisplayType.TEXTAREA)
    }).ToArray();

    private static FieldDef[] EmailTemplateFields() => CommonFields("EmailTemplate").Concat(new[]
    {
        Field("EmailTemplate", "Name", DisplayType.STRING),
        Field("EmailTemplate", "DeveloperName", DisplayType.STRING),
        Field("EmailTemplate", "Subject", DisplayType.STRING),
        Field("EmailTemplate", "Body", DisplayType.TEXTAREA)
    }).ToArray();

    private static FieldDef[] QuoteFields() => CommonFields("Quote").Concat(new[]
    {
        Field("Quote", "Name", DisplayType.STRING, nillable: false),
        Field("Quote", "OpportunityId", DisplayType.REFERENCE, "Opportunity", "Opportunity"),
        Field("Quote", "Status", DisplayType.PICKLIST),
        Field("Quote", "Pricebook2Id", DisplayType.REFERENCE, "Pricebook2", "Pricebook2")
    }).ToArray();

    private static FieldDef[] QuoteLineItemFields() => CommonFields("QuoteLineItem").Concat(new[]
    {
        Field("QuoteLineItem", "QuoteId", DisplayType.REFERENCE, "Quote", "Quote"),
        Field("QuoteLineItem", "PricebookEntryId", DisplayType.REFERENCE, "PricebookEntry", "PricebookEntry"),
        Field("QuoteLineItem", "Quantity", DisplayType.DOUBLE),
        Field("QuoteLineItem", "UnitPrice", DisplayType.CURRENCY)
    }).ToArray();

    private static FieldDef[] QuoteDocumentFields() => CommonFields("QuoteDocument").Concat(new[]
    {
        Field("QuoteDocument", "QuoteId", DisplayType.REFERENCE, "Quote", "Quote")
    }).ToArray();

    private static FieldDef[] FeedCommentFields() => CommonFields("FeedComment").Concat(new[]
    {
        Field("FeedComment", "FeedItemId", DisplayType.REFERENCE, "FeedItem", "FeedItem"),
        Field("FeedComment", "CommentBody", DisplayType.TEXTAREA)
    }).ToArray();

    private static FieldDef[] PartnerFields() => CommonFields("Partner").Concat(new[]
    {
        Field("Partner", "AccountFromId", DisplayType.REFERENCE, "AccountFrom", "Account"),
        Field("Partner", "AccountToId", DisplayType.REFERENCE, "AccountTo", "Account"),
        Field("Partner", "OpportunityId", DisplayType.REFERENCE, "Opportunity", "Opportunity"),
        Field("Partner", "Role", DisplayType.PICKLIST),
        Field("Partner", "IsPrimary", DisplayType.BOOLEAN)
    }).ToArray();

    private static FieldDef[] TaskRelationFields() => CommonFields("TaskRelation").Concat(new[]
    {
        Field("TaskRelation", "TaskId", DisplayType.REFERENCE, "Task", "Task"),
        Field("TaskRelation", "RelationId", DisplayType.REFERENCE, "Relation", "Contact,Lead")
    }).ToArray();

    private static FieldDef[] EventRelationFields() => CommonFields("EventRelation").Concat(new[]
    {
        Field("EventRelation", "EventId", DisplayType.REFERENCE, "Event", "Event"),
        Field("EventRelation", "RelationId", DisplayType.REFERENCE, "Relation", "Contact,Lead,User")
    }).ToArray();

    private static FieldDef[] TopicFields() => CommonFields("Topic").Concat(new[]
    {
        Field("Topic", "Name", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] TopicAssignmentFields() => CommonFields("TopicAssignment").Concat(new[]
    {
        Field("TopicAssignment", "TopicId", DisplayType.REFERENCE, "Topic", "Topic"),
        Field("TopicAssignment", "EntityId", DisplayType.REFERENCE, "Entity", "Account")
    }).ToArray();

    private static FieldDef[] WorkOrderFields() => CommonFields("WorkOrder").Concat(new[]
    {
        Field("WorkOrder", "Subject", DisplayType.STRING),
        Field("WorkOrder", "Status", DisplayType.PICKLIST),
        Field("WorkOrder", "AccountId", DisplayType.REFERENCE, "Account", "Account")
    }).ToArray();

    private static FieldDef[] EntitlementFields() => CommonFields("Entitlement").Concat(new[]
    {
        Field("Entitlement", "Name", DisplayType.STRING, nillable: false),
        Field("Entitlement", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Entitlement", "StartDate", DisplayType.DATE)
    }).ToArray();

    private static FieldDef[] SolutionFields() => CommonFields("Solution").Concat(new[]
    {
        Field("Solution", "SolutionName", DisplayType.STRING),
        Field("Solution", "Status", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] ServiceContractFields() => CommonFields("ServiceContract").Concat(new[]
    {
        Field("ServiceContract", "Name", DisplayType.STRING),
        Field("ServiceContract", "AccountId", DisplayType.REFERENCE, "Account", "Account")
    }).ToArray();

    private static FieldDef[] ContractLineItemFields() => CommonFields("ContractLineItem").Concat(new[]
    {
        Field("ContractLineItem", "ServiceContractId", DisplayType.REFERENCE, "ServiceContract", "ServiceContract"),
        Field("ContractLineItem", "PricebookEntryId", DisplayType.REFERENCE, "PricebookEntry", "PricebookEntry")
    }).ToArray();

    private static FieldDef[] AssetRelationshipFields() => CommonFields("AssetRelationship").Concat(new[]
    {
        Field("AssetRelationship", "AssetId", DisplayType.REFERENCE, "Asset", "Asset"),
        Field("AssetRelationship", "RelatedAssetId", DisplayType.REFERENCE, "RelatedAsset", "Asset")
    }).ToArray();

    private static FieldDef[] DocumentFields() => CommonFields("Document").Concat(new[]
    {
        Field("Document", "Name", DisplayType.STRING),
        Field("Document", "FolderId", DisplayType.REFERENCE, "Folder", "Folder"),
        Field("Document", "Body", DisplayType.BASE64)
    }).ToArray();

    private static FieldDef[] FolderFields() => CommonFields("Folder").Concat(new[]
    {
        Field("Folder", "Name", DisplayType.STRING),
        Field("Folder", "DeveloperName", DisplayType.STRING),
        Field("Folder", "Type", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] SetupFields(string objectName) => new[]
    {
        Field(objectName, "Id", DisplayType.ID),
        Field(objectName, "CreatedDate", DisplayType.DATETIME),
        Field(objectName, "CreatedById", DisplayType.REFERENCE, "CreatedBy", "User"),
        Field(objectName, "LastModifiedDate", DisplayType.DATETIME),
        Field(objectName, "LastModifiedById", DisplayType.REFERENCE, "LastModifiedBy", "User"),
        Field(objectName, "SystemModstamp", DisplayType.DATETIME)
    };

    private static FieldDef[] ApexClassFields() => SetupFields("ApexClass").Concat(new[]
    {
        Field("ApexClass", "Name", DisplayType.STRING, nillable: false),
        Field("ApexClass", "NamespacePrefix", DisplayType.STRING),
        Field("ApexClass", "Status", DisplayType.PICKLIST),
        Field("ApexClass", "IsValid", DisplayType.BOOLEAN),
        Field("ApexClass", "ApiVersion", DisplayType.DOUBLE),
        Field("ApexClass", "LengthWithoutComments", DisplayType.INTEGER)
    }).ToArray();

    private static FieldDef[] ApexTriggerFields() => SetupFields("ApexTrigger").Concat(new[]
    {
        Field("ApexTrigger", "Name", DisplayType.STRING, nillable: false),
        Field("ApexTrigger", "NamespacePrefix", DisplayType.STRING),
        Field("ApexTrigger", "TableEnumOrId", DisplayType.PICKLIST),
        Field("ApexTrigger", "Status", DisplayType.PICKLIST),
        Field("ApexTrigger", "IsValid", DisplayType.BOOLEAN),
        Field("ApexTrigger", "ApiVersion", DisplayType.DOUBLE),
        Field("ApexTrigger", "Body", DisplayType.TEXTAREA),
        Field("ApexTrigger", "LengthWithoutComments", DisplayType.INTEGER)
    }).ToArray();

    private static FieldDef[] ApexPageFields() => SetupFields("ApexPage").Concat(new[]
    {
        Field("ApexPage", "Name", DisplayType.STRING, nillable: false),
        Field("ApexPage", "MasterLabel", DisplayType.STRING),
        Field("ApexPage", "NamespacePrefix", DisplayType.STRING),
        Field("ApexPage", "ControllerType", DisplayType.PICKLIST),
        Field("ApexPage", "ControllerKey", DisplayType.STRING),
        Field("ApexPage", "ApiVersion", DisplayType.DOUBLE),
        Field("ApexPage", "Markup", DisplayType.TEXTAREA)
    }).ToArray();

    private static FieldDef[] AsyncApexJobFields() => SetupFields("AsyncApexJob").Concat(new[]
    {
        Field("AsyncApexJob", "Status", DisplayType.PICKLIST),
        Field("AsyncApexJob", "JobType", DisplayType.PICKLIST),
        Field("AsyncApexJob", "ApexClassId", DisplayType.REFERENCE, "ApexClass", "ApexClass"),
        Field("AsyncApexJob", "CronTriggerId", DisplayType.REFERENCE, "CronTrigger", "CronTrigger"),
        Field("AsyncApexJob", "MethodName", DisplayType.STRING),
        Field("AsyncApexJob", "ExtendedStatus", DisplayType.STRING),
        Field("AsyncApexJob", "JobItemsProcessed", DisplayType.INTEGER),
        Field("AsyncApexJob", "TotalJobItems", DisplayType.INTEGER),
        Field("AsyncApexJob", "NumberOfErrors", DisplayType.INTEGER),
        Field("AsyncApexJob", "CompletedDate", DisplayType.DATETIME)
    }).ToArray();

    private static FieldDef[] CronJobDetailFields() => SetupFields("CronJobDetail").Concat(new[]
    {
        Field("CronJobDetail", "Name", DisplayType.STRING),
        Field("CronJobDetail", "JobType", DisplayType.PICKLIST)
    }).ToArray();

    private static FieldDef[] CronTriggerFields() => SetupFields("CronTrigger").Concat(new[]
    {
        Field("CronTrigger", "CronJobDetailId", DisplayType.REFERENCE, "CronJobDetail", "CronJobDetail"),
        Field("CronTrigger", "State", DisplayType.PICKLIST),
        Field("CronTrigger", "NextFireTime", DisplayType.DATETIME),
        Field("CronTrigger", "PreviousFireTime", DisplayType.DATETIME),
        Field("CronTrigger", "StartTime", DisplayType.DATETIME),
        Field("CronTrigger", "EndTime", DisplayType.DATETIME),
        Field("CronTrigger", "CronExpression", DisplayType.STRING),
        Field("CronTrigger", "TimeZoneSidKey", DisplayType.STRING),
        Field("CronTrigger", "TimesTriggered", DisplayType.INTEGER),
        Field("CronTrigger", "OwnerId", DisplayType.REFERENCE, "Owner", "User")
    }).ToArray();

    private static FieldDef[] UserLicenseFields() => SetupFields("UserLicense").Concat(new[]
    {
        Field("UserLicense", "Name", DisplayType.STRING),
        Field("UserLicense", "LicenseDefinitionKey", DisplayType.STRING),
        Field("UserLicense", "Status", DisplayType.PICKLIST),
        Field("UserLicense", "TotalLicenses", DisplayType.INTEGER),
        Field("UserLicense", "UsedLicenses", DisplayType.INTEGER)
    }).ToArray();

    private static FieldDef[] BusinessHoursFields() => SetupFields("BusinessHours").Concat(new[]
    {
        Field("BusinessHours", "Name", DisplayType.STRING, nillable: false),
        Field("BusinessHours", "IsDefault", DisplayType.BOOLEAN),
        Field("BusinessHours", "IsActive", DisplayType.BOOLEAN),
        Field("BusinessHours", "TimeZoneSidKey", DisplayType.STRING),
        Field("BusinessHours", "SundayStartTime", DisplayType.TIME),
        Field("BusinessHours", "SundayEndTime", DisplayType.TIME),
        Field("BusinessHours", "MondayStartTime", DisplayType.TIME),
        Field("BusinessHours", "MondayEndTime", DisplayType.TIME),
        Field("BusinessHours", "TuesdayStartTime", DisplayType.TIME),
        Field("BusinessHours", "TuesdayEndTime", DisplayType.TIME),
        Field("BusinessHours", "WednesdayStartTime", DisplayType.TIME),
        Field("BusinessHours", "WednesdayEndTime", DisplayType.TIME),
        Field("BusinessHours", "ThursdayStartTime", DisplayType.TIME),
        Field("BusinessHours", "ThursdayEndTime", DisplayType.TIME),
        Field("BusinessHours", "FridayStartTime", DisplayType.TIME),
        Field("BusinessHours", "FridayEndTime", DisplayType.TIME),
        Field("BusinessHours", "SaturdayStartTime", DisplayType.TIME),
        Field("BusinessHours", "SaturdayEndTime", DisplayType.TIME)
    }).ToArray();

    private static FieldDef[] HolidayFields() => SetupFields("Holiday").Concat(new[]
    {
        Field("Holiday", "Name", DisplayType.STRING, nillable: false),
        Field("Holiday", "Description", DisplayType.STRING),
        Field("Holiday", "ActivityDate", DisplayType.DATE),
        Field("Holiday", "IsAllDay", DisplayType.BOOLEAN),
        Field("Holiday", "StartTimeInMinutes", DisplayType.INTEGER),
        Field("Holiday", "EndTimeInMinutes", DisplayType.INTEGER),
        Field("Holiday", "IsRecurrence", DisplayType.BOOLEAN),
        Field("Holiday", "RecurrenceType", DisplayType.PICKLIST),
        Field("Holiday", "RecurrenceInterval", DisplayType.INTEGER),
        Field("Holiday", "RecurrenceDayOfMonth", DisplayType.INTEGER),
        Field("Holiday", "RecurrenceDayOfWeekMask", DisplayType.INTEGER),
        Field("Holiday", "RecurrenceInstance", DisplayType.PICKLIST),
        Field("Holiday", "RecurrenceMonthOfYear", DisplayType.PICKLIST),
        Field("Holiday", "RecurrenceStartDate", DisplayType.DATE),
        Field("Holiday", "RecurrenceEndDateOnly", DisplayType.DATE),
        Field("Holiday", "NextOccurrenceDate", DisplayType.DATE)
    }).ToArray();

    private static FieldDef Field(string objectName, string name, DisplayType type, string relationshipName = null, string referenceTo = null, bool nillable = true)
        => new(objectName, name, type, relationshipName, referenceTo, nillable);
}

public sealed record FieldDef(string ObjectName, string Name, DisplayType Type, string RelationshipName, string ReferenceTo, bool Nillable, string[] PicklistValues = null, string Formula = null, bool TreatBlanksAsZero = false, int Scale = 0, string SummaryOperation = null, string SummaryForeignKey = null, string SummarizedField = null, string SummaryFilterField = null, string SummaryFilterOperation = null, string SummaryFilterValue = null, bool Createable = true, bool Updateable = true, bool MasterDetail = false, string SummaryFilters = null, string[] PicklistLabels = null, string PicklistDefault = null, bool[] PicklistActive = null, string ControllingField = null, string[] PicklistDependencyControllers = null)
{
    public FieldMetadata Metadata { get; init; }
}

public sealed record ChildRelationshipDef(string RelationshipName, string ChildObject, string FieldName);
