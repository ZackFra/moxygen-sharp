using Apex.SObjects;
using Apex.System;

namespace Apex.System;

public static class SchemaCatalog
{
    private static readonly Dictionary<string, SObjectType> Types = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> PrefixToName = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Func<SObject>> Factories = new(StringComparer.OrdinalIgnoreCase);
    private static int customPrefixCount;

    static SchemaCatalog()
    {
        RegisterStandard("Account", "001", AccountFields(), AccountChildren());
        RegisterStandard("Contact", "003", ContactFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Opportunity", "006", OpportunityFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Lead", "00Q", LeadFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Case", "500", CaseFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("User", "005", UserFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Organization", "00D", OrganizationFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Task", "00T", ActivityFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Event", "00U", ActivityFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Campaign", "701", NameFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Product2", "01t", ProductFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Pricebook2", "01s", PricebookFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("PricebookEntry", "01u", PricebookEntryFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("OpportunityLineItem", "00k", OpportunityLineItemFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ContentDocumentLink", "06A", ContentDocumentLinkFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Order", "801", OrderFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("OrderItem", "802", OrderItemFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("CaseComment", "00a", CaseCommentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Note", "002", NoteFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("FeedItem", "0D5", FeedItemFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Asset", "02i", NameFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Contract", "800", NameFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("RecordType", "012", RecordTypeFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Profile", "00e", NameFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("UserRole", "00E", NameFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Group", "00G", GroupFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("StaticResource", "081", StaticResourceFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("QuickText", "574", QuickTextFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Attachment", "00P", AttachmentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ContentVersion", "068", ContentVersionFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("ContentDocument", "069", ContentDocumentFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("AggregateResult", "000", NameFields(), Array.Empty<ChildRelationshipDef>());
        RegisterStandard("Name", "000", PolymorphicNameFields(), Array.Empty<ChildRelationshipDef>());
    }

    public static Map<string, SObjectType> GlobalDescribe()
    {
        var map = new Map<string, SObjectType>();
        foreach (var pair in Types)
        {
            map.put(pair.Key, pair.Value);
        }

        return map;
    }

    public static bool Contains(string apiName) => !string.IsNullOrWhiteSpace(apiName) && Types.ContainsKey(apiName);

    public static SObjectType GetType(string apiName)
    {
        if (string.IsNullOrWhiteSpace(apiName))
        {
            return null;
        }

        if (Types.TryGetValue(apiName, out var type))
        {
            return type;
        }

        RegisterCustom(apiName);
        return Types[apiName];
    }

    public static SObject NewSObject(string apiName)
    {
        var canonical = Types.Keys.FirstOrDefault(k => string.Equals(k, apiName, StringComparison.OrdinalIgnoreCase)) ?? apiName;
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
            "Group" => new Group(),
            "StaticResource" => new StaticResource(),
            "Attachment" => new Attachment(),
            "ContentVersion" => new ContentVersion(),
            "ContentDocument" => new ContentDocument(),
            "QuickText" => new QuickText(),
            _ => new SObject(apiName)
        };
    }

    public static SObjectType TypeFromId(ID id)
    {
        var prefix = id?.ToString();
        if (prefix == null || prefix.Length < 3)
        {
            return null;
        }

        prefix = prefix.Substring(0, 3);
        return PrefixToName.TryGetValue(prefix, out var name) ? GetType(name) : GetType("Account");
    }

    public static void RegisterCustom(string apiName)
    {
        RegisterCustom(apiName, null, null, null);
    }

    public static void RegisterCustom(string apiName, string prefix, FieldDef[] extraFields, Func<SObject> factory)
    {
        if (string.IsNullOrWhiteSpace(apiName))
        {
            return;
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
        if (extraFields != null)
        {
            fields = fields.Concat(extraFields);
        }

        Register(apiName, prefix, fields.GroupBy(field => field.Name, StringComparer.OrdinalIgnoreCase).Select(group => group.Last()).ToArray(), Array.Empty<ChildRelationshipDef>(), isCustom: true);
    }

    private static string NextCustomPrefix()
    {
        var index = customPrefixCount++;
        return "a" + index.ToString("00");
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
        Field("QuickText", "Channel", DisplayType.MULTIPICKLIST)
    }).ToArray();

    private static FieldDef[] AccountFields() => CommonFields("Account").Concat(new[]
    {
        Field("Account", "Name", DisplayType.STRING, nillable: false),
        Field("Account", "Type", DisplayType.PICKLIST),
        Field("Account", "Industry", DisplayType.PICKLIST) with { PicklistValues = new[] { "Agriculture", "Tech", "Finance" } },
        Field("Account", "Phone", DisplayType.PHONE),
        Field("Account", "Website", DisplayType.URL),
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
        new ChildRelationshipDef("Events", "Event", "WhatId")
    };

    private static FieldDef[] ContactFields() => CommonFields("Contact").Concat(new[]
    {
        Field("Contact", "LastName", DisplayType.STRING, nillable: false),
        Field("Contact", "FirstName", DisplayType.STRING),
        Field("Contact", "Name", DisplayType.STRING),
        Field("Contact", "Email", DisplayType.EMAIL),
        Field("Contact", "Phone", DisplayType.PHONE),
        Field("Contact", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Contact", "Title", DisplayType.STRING),
        Field("Contact", "MailingCity", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] OpportunityFields() => CommonFields("Opportunity").Concat(new[]
    {
        Field("Opportunity", "Name", DisplayType.STRING, nillable: false),
        Field("Opportunity", "AccountId", DisplayType.REFERENCE, "Account", "Account"),
        Field("Opportunity", "StageName", DisplayType.PICKLIST, nillable: false),
        Field("Opportunity", "CloseDate", DisplayType.DATE, nillable: false),
        Field("Opportunity", "Amount", DisplayType.CURRENCY),
        Field("Opportunity", "Probability", DisplayType.PERCENT),
        Field("Opportunity", "Pricebook2Id", DisplayType.REFERENCE, "Pricebook2", "Pricebook2")
    }).ToArray();

    private static FieldDef[] LeadFields() => CommonFields("Lead").Concat(new[]
    {
        Field("Lead", "LastName", DisplayType.STRING, nillable: false),
        Field("Lead", "FirstName", DisplayType.STRING),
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
        Field("Lead", "Name", DisplayType.STRING)
    }).ToArray();

    private static FieldDef[] CaseFields() => CommonFields("Case").Where(field => field.Name != "OwnerId").Concat(new[]
    {
        Field("Case", "OwnerId", DisplayType.REFERENCE, "Owner", "User,Group"),
        Field("Case", "Subject", DisplayType.STRING),
        Field("Case", "Status", DisplayType.PICKLIST),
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

    private static FieldDef[] ActivityFields() => CommonFields("Task").Concat(new[]
    {
        Field("Task", "Subject", DisplayType.STRING),
        Field("Task", "Status", DisplayType.PICKLIST),
        Field("Task", "WhatId", DisplayType.REFERENCE, "What", "Account,Opportunity,Case,Contact"),
        Field("Task", "WhoId", DisplayType.REFERENCE, "Who", "Contact,Lead"),
        Field("Task", "CompletedDateTime", DisplayType.DATETIME),
        Field("Task", "ActivityDate", DisplayType.DATE),
        Field("Task", "Priority", DisplayType.PICKLIST)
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
        Field("RecordType", "SobjectType", DisplayType.STRING)
    }).ToArray();

    private static FieldDef Field(string objectName, string name, DisplayType type, string relationshipName = null, string referenceTo = null, bool nillable = true)
        => new(objectName, name, type, relationshipName, referenceTo, nillable);
}

public sealed record FieldDef(string ObjectName, string Name, DisplayType Type, string RelationshipName, string ReferenceTo, bool Nillable, string[] PicklistValues = null, string Formula = null, bool TreatBlanksAsZero = false, int Scale = 0);
public sealed record ChildRelationshipDef(string RelationshipName, string ChildObject, string FieldName);
