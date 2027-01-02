using Apex.System;

namespace Apex.SObjects;

public partial class Account : SObject
{
    public Account() : base("Account") { }
    public Address BillingAddress => Address.FromRecord(this, "Billing");
    public Address ShippingAddress => Address.FromRecord(this, "Shipping");
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Account");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public int? NumberOfEmployees { get => get("NumberOfEmployees") as int? ?? (get("NumberOfEmployees") == null ? null : Convert.ToInt32(get("NumberOfEmployees"))); set => put("NumberOfEmployees", value); }
    public decimal? AnnualRevenue { get => get("AnnualRevenue") == null ? null : Convert.ToDecimal(get("AnnualRevenue")); set => put("AnnualRevenue", value); }
    public ID ParentId { get => get("ParentId") as ID; set => put("ParentId", value); }
    public new string Type { get => TextField("Type"); set => put("Type", value); }
    public string Industry { get => TextField("Industry"); set => put("Industry", value); }
    public string Website { get => TextField("Website"); set => put("Website", value); }
    public string BillingCity { get => TextField("BillingCity"); set => put("BillingCity", value); }
    public string BillingState { get => TextField("BillingState"); set => put("BillingState", value); }
    public string BillingCountry { get => TextField("BillingCountry"); set => put("BillingCountry", value); }
    public string ShippingCity { get => TextField("ShippingCity"); set => put("ShippingCity", value); }
    public string AccountNumber { get => TextField("AccountNumber"); set => put("AccountNumber", value); }
    public string Fax { get => TextField("Fax"); set => put("Fax", value); }
    public SObject Parent { get => getSObject("Parent"); set => AssignParent("Parent", value); }
    public Apex.System.List<Contact> Contacts => CastChildren<Contact>(getSObjects("Contacts"));
    public Apex.System.List<Opportunity> Opportunities => CastChildren<Opportunity>(getSObjects("Opportunities"));
    public Apex.System.List<Task> Tasks => CastChildren<Task>(getSObjects("Tasks"));

    private static Apex.System.List<T> CastChildren<T>(Apex.System.List<SObject> records) where T : SObject
    {
        if (records == null)
        {
            return new Apex.System.List<T>();
        }

        var result = new Apex.System.List<T>();
        foreach (var record in records)
        {
            result.add(record as T);
        }

        return result;
    }
}

public partial class Contact : SObject
{
    public Contact() : base("Contact") { }
    public Address MailingAddress => Address.FromRecord(this, "Mailing");
    public Address OtherAddress => Address.FromRecord(this, "Other");
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Contact");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string LastName { get => TextField("LastName"); set => put("LastName", value); }
    public new string FirstName { get => TextField("FirstName"); set => put("FirstName", value); }
    public new string Email { get => TextField("Email"); set => put("Email", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public new string Phone { get => TextField("Phone"); set => put("Phone", value); }
    public string Title { get => TextField("Title"); set => put("Title", value); }
    public string MailingCity { get => TextField("MailingCity"); set => put("MailingCity", value); }
    public bool? HasOptedOutOfEmail
    {
        get
        {
            var value = get("HasOptedOutOfEmail");
            if (value is bool flag) return flag;
            return value == null ? false : Convert.ToBoolean(value);
        }
        set => put("HasOptedOutOfEmail", value);
    }
    public SObject Account { get => getSObject("Account"); set => AssignParent("Account", value); }
}

public partial class Opportunity : SObject
{
    public Opportunity() : base("Opportunity") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Opportunity");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public string StageName { get => TextField("StageName"); set => put("StageName", value); }
    public Date CloseDate { get => get("CloseDate") as Date; set => put("CloseDate", value); }
    public decimal? Amount { get => get("Amount") == null ? null : Convert.ToDecimal(get("Amount")); set => put("Amount", value); }
    public decimal? Probability { get => get("Probability") == null ? null : Convert.ToDecimal(get("Probability")); set => put("Probability", value); }
    public ID Pricebook2Id { get => get("Pricebook2Id") as ID; set => put("Pricebook2Id", value); }
    public SObject Account { get => getSObject("Account"); set => AssignParent("Account", value); }
}

public partial class Lead : SObject
{
    public Lead() : base("Lead") { }
    public Address Address => Apex.System.Address.FromRecord(this, "");
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Lead");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string FirstName { get => TextField("FirstName"); set => put("FirstName", value); }
    public new string LastName { get => TextField("LastName"); set => put("LastName", value); }
    public string Company { get => TextField("Company"); set => put("Company", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public new string Email { get => TextField("Email"); set => put("Email", value); }
    public new string Phone { get => TextField("Phone"); set => put("Phone", value); }
    public bool? IsConverted
    {
        get
        {
            var value = get("IsConverted");
            if (value is bool flag) return flag;
            return value == null ? false : Convert.ToBoolean(value);
        }
        set => put("IsConverted", value);
    }
    public ID ConvertedAccountId { get => AsLeadId(get("ConvertedAccountId")); set => put("ConvertedAccountId", value); }
    public ID ConvertedContactId { get => AsLeadId(get("ConvertedContactId")); set => put("ConvertedContactId", value); }
    public ID ConvertedOpportunityId { get => AsLeadId(get("ConvertedOpportunityId")); set => put("ConvertedOpportunityId", value); }
    public Date ConvertedDate { get => get("ConvertedDate") as Date; set => put("ConvertedDate", value); }
    public Date LastActivityDate { get => get("LastActivityDate") as Date; set => put("LastActivityDate", value); }
    public bool? HasOptedOutOfEmail
    {
        get
        {
            var value = get("HasOptedOutOfEmail");
            if (value is bool flag) return flag;
            return value == null ? false : Convert.ToBoolean(value);
        }
        set => put("HasOptedOutOfEmail", value);
    }

    private static ID AsLeadId(object value) => value as ID ?? (value is string text ? ID.valueOf(text) : null);
}

public partial class Case : SObject
{
    public Case() : base("Case") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Case");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Subject { get => TextField("Subject"); set => put("Subject", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public ID ContactId { get => get("ContactId") as ID; set => put("ContactId", value); }
    public string Origin { get => TextField("Origin"); set => put("Origin", value); }
    public string CaseNumber { get => TextField("CaseNumber"); set => put("CaseNumber", value); }
    public new string Type { get => TextField("Type"); set => put("Type", value); }
    public SObject Account { get => getSObject("Account"); set => AssignParent("Account", value); }
    public SObject Contact { get => getSObject("Contact"); set => AssignParent("Contact", value); }
}

public partial class User : SObject
{
    public User() : base("User") { }
    public Address Address => Apex.System.Address.FromRecord(this, "");
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("User");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string FirstName { get => TextField("FirstName"); set => put("FirstName", value); }
    public new string LastName { get => TextField("LastName"); set => put("LastName", value); }
    public string Username { get => TextField("Username"); set => put("Username", value); }
    public new string Email { get => TextField("Email"); set => put("Email", value); }
    public string Alias { get => TextField("Alias"); set => put("Alias", value); }
    public string TimeZoneSidKey { get => TextField("TimeZoneSidKey"); set => put("TimeZoneSidKey", value); }
    public string LocaleSidKey { get => TextField("LocaleSidKey"); set => put("LocaleSidKey", value); }
    public string EmailEncodingKey { get => TextField("EmailEncodingKey"); set => put("EmailEncodingKey", value); }
    public string LanguageLocaleKey { get => TextField("LanguageLocaleKey"); set => put("LanguageLocaleKey", value); }
    public ID ProfileId { get => get("ProfileId") as ID; set => put("ProfileId", value); }
    public ID UserRoleId { get => get("UserRoleId") as ID; set => put("UserRoleId", value); }
    public ID ManagerId { get => get("ManagerId") as ID; set => put("ManagerId", value); }
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public bool? IsActive { get => CheckboxField("IsActive"); set => put("IsActive", value); }
}

public partial class Organization : SObject
{
    public Organization() : base("Organization") { }
    public int FiscalYearStartMonth { get => Convert.ToInt32(get("FiscalYearStartMonth") ?? 1); set => put("FiscalYearStartMonth", value); }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Organization");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
}

public partial class Task : SObject
{
    public Task() : base("Task") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Task");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Subject { get => TextField("Subject"); set => put("Subject", value); }
    public ID WhatId { get => get("WhatId") as ID; set => put("WhatId", value); }
    public ID WhoId { get => get("WhoId") as ID; set => put("WhoId", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public string Priority { get => TextField("Priority"); set => put("Priority", value); }
    public Date ActivityDate { get => get("ActivityDate") as Date; set => put("ActivityDate", value); }
    public SObject What { get => getSObject("What"); set => AssignParent("What", value); }
    public SObject Who { get => getSObject("Who"); set => AssignParent("Who", value); }
    public SObject Account { get => getSObject("Account"); set => AssignParent("Account", value); }
    public Datetime CompletedDateTime { get => get("CompletedDateTime") as Datetime; set => put("CompletedDateTime", value); }
}

public partial class Event : SObject
{
    public Event() : base("Event") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Event");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Subject { get => TextField("Subject"); set => put("Subject", value); }
    public ID WhatId { get => get("WhatId") as ID; set => put("WhatId", value); }
    public ID WhoId { get => get("WhoId") as ID; set => put("WhoId", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public Datetime StartDateTime { get => get("StartDateTime") as Datetime; set => put("StartDateTime", value); }
    public Datetime EndDateTime { get => get("EndDateTime") as Datetime; set => put("EndDateTime", value); }
    public Date ActivityDate { get => get("ActivityDate") as Date; set => put("ActivityDate", value); }
    public SObject What { get => getSObject("What"); set => AssignParent("What", value); }
    public SObject Who { get => getSObject("Who"); set => AssignParent("Who", value); }
    public SObject Account { get => getSObject("Account"); set => AssignParent("Account", value); }
}
public partial class Campaign : SObject { public Campaign() : base("Campaign") { } public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Campaign"); public static Apex.System.SObjectType getSObjectType() => SObjectType; }
public partial class Product2 : SObject
{
    public Product2() : base("Product2") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Product2");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public bool? IsActive { get => CheckboxField("IsActive"); set => put("IsActive", value); }
    public string ProductCode { get => TextField("ProductCode"); set => put("ProductCode", value); }
}
public partial class Pricebook2 : SObject
{
    public Pricebook2() : base("Pricebook2") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Pricebook2");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public bool? IsActive { get => CheckboxField("IsActive"); set => put("IsActive", value); }
    public bool? IsStandard { get => CheckboxField("IsStandard"); set => put("IsStandard", value); }
}
public partial class PricebookEntry : SObject
{
    public PricebookEntry() : base("PricebookEntry") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("PricebookEntry");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID Pricebook2Id { get => get("Pricebook2Id") as ID; set => put("Pricebook2Id", value); }
    public ID Product2Id { get => get("Product2Id") as ID; set => put("Product2Id", value); }
    public decimal? UnitPrice { get => get("UnitPrice") == null ? null : Convert.ToDecimal(get("UnitPrice")); set => put("UnitPrice", value); }
    public bool? IsActive { get => CheckboxField("IsActive"); set => put("IsActive", value); }
    public bool? UseStandardPrice { get => CheckboxField("UseStandardPrice"); set => put("UseStandardPrice", value); }
}
public partial class OpportunityLineItem : SObject
{
    public OpportunityLineItem() : base("OpportunityLineItem") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("OpportunityLineItem");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID OpportunityId { get => get("OpportunityId") as ID; set => put("OpportunityId", value); }
    public ID PricebookEntryId { get => get("PricebookEntryId") as ID; set => put("PricebookEntryId", value); }
    public ID Product2Id { get => get("Product2Id") as ID; set => put("Product2Id", value); }
    public decimal? Quantity { get => get("Quantity") == null ? null : Convert.ToDecimal(get("Quantity")); set => put("Quantity", value); }
    public decimal? UnitPrice { get => get("UnitPrice") == null ? null : Convert.ToDecimal(get("UnitPrice")); set => put("UnitPrice", value); }
    public decimal? TotalPrice { get => get("TotalPrice") == null ? null : Convert.ToDecimal(get("TotalPrice")); set => put("TotalPrice", value); }
}
public partial class ContentDocumentLink : SObject
{
    public ContentDocumentLink() : base("ContentDocumentLink") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ContentDocumentLink");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ContentDocumentId { get => get("ContentDocumentId") as ID; set => put("ContentDocumentId", value); }
    public ID LinkedEntityId { get => get("LinkedEntityId") as ID; set => put("LinkedEntityId", value); }
    public string ShareType { get => TextField("ShareType"); set => put("ShareType", value); }
    public string Visibility { get => TextField("Visibility"); set => put("Visibility", value); }
}
public partial class Order : SObject
{
    public Order() : base("Order") { }
    public Address BillingAddress => Address.FromRecord(this, "Billing");
    public Address ShippingAddress => Address.FromRecord(this, "Shipping");
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Order");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public string Status { get => TextField("Status"); set => put("Status", value); }
    public Date EffectiveDate { get => get("EffectiveDate") as Date; set => put("EffectiveDate", value); }
    public ID Pricebook2Id { get => get("Pricebook2Id") as ID; set => put("Pricebook2Id", value); }
}
public partial class OrderItem : SObject
{
    public OrderItem() : base("OrderItem") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("OrderItem");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID OrderId { get => get("OrderId") as ID; set => put("OrderId", value); }
    public ID PricebookEntryId { get => get("PricebookEntryId") as ID; set => put("PricebookEntryId", value); }
    public ID Product2Id { get => get("Product2Id") as ID; set => put("Product2Id", value); }
    public decimal? Quantity { get => get("Quantity") == null ? null : Convert.ToDecimal(get("Quantity")); set => put("Quantity", value); }
    public decimal? UnitPrice { get => get("UnitPrice") == null ? null : Convert.ToDecimal(get("UnitPrice")); set => put("UnitPrice", value); }
}
public partial class CaseComment : SObject
{
    public CaseComment() : base("CaseComment") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("CaseComment");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ParentId { get => get("ParentId") as ID; set => put("ParentId", value); }
    public string CommentBody { get => TextField("CommentBody"); set => put("CommentBody", value); }
}
public partial class Note : SObject
{
    public Note() : base("Note") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Note");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public string Title { get => TextField("Title"); set => put("Title", value); }
    public string Body { get => TextField("Body"); set => put("Body", value); }
    public ID ParentId { get => get("ParentId") as ID; set => put("ParentId", value); }
}
public partial class FeedItem : SObject
{
    public FeedItem() : base("FeedItem") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("FeedItem");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ParentId { get => get("ParentId") as ID; set => put("ParentId", value); }
    public string Body { get => TextField("Body"); set => put("Body", value); }
    public string Type { get => TextField("Type"); set => put("Type", value); }
}
public partial class Asset : SObject
{
    public Asset() : base("Asset") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Asset");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public ID ContactId { get => get("ContactId") as ID; set => put("ContactId", value); }
    public ID Product2Id { get => get("Product2Id") as ID; set => put("Product2Id", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public string SerialNumber { get => TextField("SerialNumber"); set => put("SerialNumber", value); }
}
public partial class Contract : SObject
{
    public Contract() : base("Contract") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Contract");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public Date StartDate { get => get("StartDate") as Date; set => put("StartDate", value); }
    public int ContractTerm { get => get("ContractTerm") == null ? 0 : Convert.ToInt32(get("ContractTerm")); set => put("ContractTerm", value); }
}
public partial class RecordType : SObject
{
    public RecordType() : base("RecordType") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("RecordType");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string DeveloperName { get => TextField("DeveloperName"); set => put("DeveloperName", value); }
    public string SobjectType { get => TextField("SobjectType"); set => put("SobjectType", value); }
    public bool? IsActive { get => CheckboxField("IsActive"); set => put("IsActive", value); }
    public new string Description { get => TextField("Description"); set => put("Description", value); }
    public string NamespacePrefix { get => TextField("NamespacePrefix"); set => put("NamespacePrefix", value); }

    private static bool? AsBool(object value)
    {
        if (value is bool flag) return flag;
        return value == null ? false : Convert.ToBoolean(value);
    }
}
public partial class Profile : SObject
{
    public Profile() : base("Profile") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Profile");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string DeveloperName { get => TextField("DeveloperName"); set => put("DeveloperName", value); }
}
public partial class UserRole : SObject
{
    public UserRole() : base("UserRole") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("UserRole");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string DeveloperName { get => TextField("DeveloperName"); set => put("DeveloperName", value); }
}
public partial class CampaignMember : SObject
{
    public CampaignMember() : base("CampaignMember") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("CampaignMember");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID CampaignId { get => get("CampaignId") as ID; set => put("CampaignId", value); }
    public ID LeadId { get => get("LeadId") as ID; set => put("LeadId", value); }
    public ID ContactId { get => get("ContactId") as ID; set => put("ContactId", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
}
public partial class CampaignMemberStatus : SObject
{
    public CampaignMemberStatus() : base("CampaignMemberStatus") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("CampaignMemberStatus");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID CampaignId { get => get("CampaignId") as ID; set => put("CampaignId", value); }
    public string Label { get => TextField("Label"); set => put("Label", value); }
    public bool IsDefault { get => get("IsDefault") is bool value && value; set => put("IsDefault", value); }
    public bool HasResponded { get => get("HasResponded") is bool value && value; set => put("HasResponded", value); }
}
public partial class OpportunityContactRole : SObject
{
    public OpportunityContactRole() : base("OpportunityContactRole") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("OpportunityContactRole");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID OpportunityId { get => get("OpportunityId") as ID; set => put("OpportunityId", value); }
    public ID ContactId { get => get("ContactId") as ID; set => put("ContactId", value); }
    public string Role { get => TextField("Role"); set => put("Role", value); }
    public bool IsPrimary { get => get("IsPrimary") is bool value && value; set => put("IsPrimary", value); }
}
public partial class OpportunityTeamMember : SObject
{
    public OpportunityTeamMember() : base("OpportunityTeamMember") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("OpportunityTeamMember");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID OpportunityId { get => get("OpportunityId") as ID; set => put("OpportunityId", value); }
    public ID UserId { get => get("UserId") as ID; set => put("UserId", value); }
    public string TeamMemberRole { get => TextField("TeamMemberRole"); set => put("TeamMemberRole", value); }
}
public partial class OpportunityCompetitor : SObject
{
    public OpportunityCompetitor() : base("OpportunityCompetitor") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("OpportunityCompetitor");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID OpportunityId { get => get("OpportunityId") as ID; set => put("OpportunityId", value); }
    public string CompetitorName { get => TextField("CompetitorName"); set => put("CompetitorName", value); }
}
public partial class OpportunityHistory : SObject
{
    public OpportunityHistory() : base("OpportunityHistory") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("OpportunityHistory");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID OpportunityId { get => get("OpportunityId") as ID; set => put("OpportunityId", value); }
    public string StageName { get => TextField("StageName"); set => put("StageName", value); }
}
public partial class AccountContactRelation : SObject
{
    public AccountContactRelation() : base("AccountContactRelation") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("AccountContactRelation");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public ID ContactId { get => get("ContactId") as ID; set => put("ContactId", value); }
    public string Roles { get => TextField("Roles"); set => put("Roles", value); }
    public bool IsDirect { get => get("IsDirect") is bool value && value; set => put("IsDirect", value); }
}
public partial class AccountContactRole : SObject
{
    public AccountContactRole() : base("AccountContactRole") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("AccountContactRole");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public ID ContactId { get => get("ContactId") as ID; set => put("ContactId", value); }
    public string Role { get => TextField("Role"); set => put("Role", value); }
    public bool IsPrimary { get => get("IsPrimary") is bool value && value; set => put("IsPrimary", value); }
}
public partial class AccountTeamMember : SObject
{
    public AccountTeamMember() : base("AccountTeamMember") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("AccountTeamMember");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public ID UserId { get => get("UserId") as ID; set => put("UserId", value); }
    public string TeamMemberRole { get => TextField("TeamMemberRole"); set => put("TeamMemberRole", value); }
}
public partial class CaseContactRole : SObject
{
    public CaseContactRole() : base("CaseContactRole") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("CaseContactRole");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID CasesId { get => get("CasesId") as ID; set => put("CasesId", value); }
    public ID ContactId { get => get("ContactId") as ID; set => put("ContactId", value); }
    public string Role { get => TextField("Role"); set => put("Role", value); }
}
public partial class CaseTeamMember : SObject
{
    public CaseTeamMember() : base("CaseTeamMember") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("CaseTeamMember");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ParentId { get => get("ParentId") as ID; set => put("ParentId", value); }
    public ID MemberId { get => get("MemberId") as ID; set => put("MemberId", value); }
    public ID TeamRoleId { get => get("TeamRoleId") as ID; set => put("TeamRoleId", value); }
}
public partial class GroupMember : SObject
{
    public GroupMember() : base("GroupMember") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("GroupMember");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID GroupId { get => get("GroupId") as ID; set => put("GroupId", value); }
    public ID UserOrGroupId { get => get("UserOrGroupId") as ID; set => put("UserOrGroupId", value); }
}
public partial class PermissionSet : SObject
{
    public PermissionSet() : base("PermissionSet") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("PermissionSet");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string Label { get => TextField("Label"); set => put("Label", value); }
}
public partial class PermissionSetAssignment : SObject
{
    public PermissionSetAssignment() : base("PermissionSetAssignment") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("PermissionSetAssignment");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID AssigneeId { get => get("AssigneeId") as ID; set => put("AssigneeId", value); }
    public ID PermissionSetId { get => get("PermissionSetId") as ID; set => put("PermissionSetId", value); }
}
public partial class CustomPermission : SObject
{
    public CustomPermission() : base("CustomPermission") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("CustomPermission");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public string DeveloperName { get => TextField("DeveloperName"); set => put("DeveloperName", value); }
    public string MasterLabel { get => TextField("MasterLabel"); set => put("MasterLabel", value); }
    public string Label { get => TextField("Label"); set => put("Label", value); }
    public new string Description { get => TextField("Description"); set => put("Description", value); }
    public string NamespacePrefix { get => TextField("NamespacePrefix"); set => put("NamespacePrefix", value); }
}
public partial class SetupEntityAccess : SObject
{
    public SetupEntityAccess() : base("SetupEntityAccess") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("SetupEntityAccess");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ParentId { get => AsId(get("ParentId")); set => put("ParentId", value); }
    public ID SetupEntityId { get => AsId(get("SetupEntityId")); set => put("SetupEntityId", value); }
    public string SetupEntityType { get => TextField("SetupEntityType"); set => put("SetupEntityType", value); }
    public SObject Parent { get => getSObject("Parent"); set => AssignParent("Parent", value); }

    private static ID AsId(object value)
    {
        if (value is ID id) return id;
        return value is string text && !string.IsNullOrWhiteSpace(text) ? ID.valueOf(text) : null;
    }
}
public partial class EmailMessage : SObject
{
    public EmailMessage() : base("EmailMessage") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("EmailMessage");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Subject { get => TextField("Subject"); set => put("Subject", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public ID ParentId { get => get("ParentId") as ID; set => put("ParentId", value); }
    public string FromAddress { get => TextField("FromAddress"); set => put("FromAddress", value); }
    public string ToAddress { get => TextField("ToAddress"); set => put("ToAddress", value); }
    public string TextBody { get => TextField("TextBody"); set => put("TextBody", value); }
}
public partial class EmailTemplate : SObject
{
    public EmailTemplate() : base("EmailTemplate") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("EmailTemplate");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string DeveloperName { get => TextField("DeveloperName"); set => put("DeveloperName", value); }
    public new string Subject { get => TextField("Subject"); set => put("Subject", value); }
    public string Body
    {
        get
        {
            var value = get("Body");
            if (value is Apex.System.Blob blob)
            {
                return blob.toString();
            }

            return value as string ?? value?.ToString();
        }
        set => put("Body", value);
    }
}
public partial class Quote : SObject
{
    public Quote() : base("Quote") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Quote");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public ID OpportunityId { get => get("OpportunityId") as ID; set => put("OpportunityId", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public ID Pricebook2Id { get => get("Pricebook2Id") as ID; set => put("Pricebook2Id", value); }
}
public partial class QuoteLineItem : SObject
{
    public QuoteLineItem() : base("QuoteLineItem") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("QuoteLineItem");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID QuoteId { get => get("QuoteId") as ID; set => put("QuoteId", value); }
    public ID PricebookEntryId { get => get("PricebookEntryId") as ID; set => put("PricebookEntryId", value); }
    public decimal? Quantity { get => get("Quantity") == null ? null : Convert.ToDecimal(get("Quantity")); set => put("Quantity", value); }
    public decimal? UnitPrice { get => get("UnitPrice") == null ? null : Convert.ToDecimal(get("UnitPrice")); set => put("UnitPrice", value); }
}
public partial class QuoteDocument : SObject
{
    public QuoteDocument() : base("QuoteDocument") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("QuoteDocument");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID QuoteId { get => get("QuoteId") as ID; set => put("QuoteId", value); }
}
public partial class FeedComment : SObject
{
    public FeedComment() : base("FeedComment") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("FeedComment");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID FeedItemId { get => get("FeedItemId") as ID; set => put("FeedItemId", value); }
    public string CommentBody { get => TextField("CommentBody"); set => put("CommentBody", value); }
}
public partial class Partner : SObject
{
    public Partner() : base("Partner") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Partner");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID AccountFromId { get => get("AccountFromId") as ID; set => put("AccountFromId", value); }
    public ID AccountToId { get => get("AccountToId") as ID; set => put("AccountToId", value); }
    public ID OpportunityId { get => get("OpportunityId") as ID; set => put("OpportunityId", value); }
    public string Role { get => TextField("Role"); set => put("Role", value); }
}
public partial class TaskRelation : SObject
{
    public TaskRelation() : base("TaskRelation") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("TaskRelation");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID TaskId { get => get("TaskId") as ID; set => put("TaskId", value); }
    public ID RelationId { get => get("RelationId") as ID; set => put("RelationId", value); }
}
public partial class EventRelation : SObject
{
    public EventRelation() : base("EventRelation") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("EventRelation");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID EventId { get => get("EventId") as ID; set => put("EventId", value); }
    public ID RelationId { get => get("RelationId") as ID; set => put("RelationId", value); }
}
public partial class Topic : SObject
{
    public Topic() : base("Topic") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Topic");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
}
public partial class TopicAssignment : SObject
{
    public TopicAssignment() : base("TopicAssignment") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("TopicAssignment");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID TopicId { get => get("TopicId") as ID; set => put("TopicId", value); }
    public ID EntityId { get => get("EntityId") as ID; set => put("EntityId", value); }
}
public partial class WorkOrder : SObject
{
    public WorkOrder() : base("WorkOrder") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("WorkOrder");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Subject { get => TextField("Subject"); set => put("Subject", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
}
public partial class Entitlement : SObject
{
    public Entitlement() : base("Entitlement") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Entitlement");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
    public Date StartDate { get => get("StartDate") as Date; set => put("StartDate", value); }
}
public partial class Solution : SObject
{
    public Solution() : base("Solution") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Solution");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public string SolutionName { get => TextField("SolutionName"); set => put("SolutionName", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
}
public partial class ServiceContract : SObject
{
    public ServiceContract() : base("ServiceContract") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ServiceContract");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public ID AccountId { get => get("AccountId") as ID; set => put("AccountId", value); }
}
public partial class ContractLineItem : SObject
{
    public ContractLineItem() : base("ContractLineItem") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ContractLineItem");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID ServiceContractId { get => get("ServiceContractId") as ID; set => put("ServiceContractId", value); }
    public ID PricebookEntryId { get => get("PricebookEntryId") as ID; set => put("PricebookEntryId", value); }
}
public partial class AssetRelationship : SObject
{
    public AssetRelationship() : base("AssetRelationship") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("AssetRelationship");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID AssetId { get => get("AssetId") as ID; set => put("AssetId", value); }
    public ID RelatedAssetId { get => get("RelatedAssetId") as ID; set => put("RelatedAssetId", value); }
}
public partial class Document : SObject
{
    public Document() : base("Document") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Document");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public ID FolderId { get => get("FolderId") as ID; set => put("FolderId", value); }
    public Blob Body { get => get("Body") as Blob; set => put("Body", value); }
}
public partial class Folder : SObject
{
    public Folder() : base("Folder") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Folder");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string DeveloperName { get => TextField("DeveloperName"); set => put("DeveloperName", value); }
    public new string Type { get => TextField("Type"); set => put("Type", value); }
}
public partial class Group : SObject
{
    public Group() : base("Group") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Group");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string DeveloperName { get => TextField("DeveloperName"); set => put("DeveloperName", value); }
}
public partial class Name : SObject { public Name() : base("Name") { } public new static Apex.System.SObjectType getSObjectType() => SchemaCatalog.GetType("Name"); }
public partial class StaticResource : SObject
{
    public StaticResource() : base("StaticResource") { }
    public Blob Body
    {
        get
        {
            var value = get("Body");
            if (value is Blob blob) return blob;
            if (value is string text) return Blob.valueOf(text);
            return null;
        }
        set => put("Body", value);
    }
    public Blob body { get => Body; set => Body = value; }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("StaticResource");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
}
public partial class Attachment : SObject
{
    public Attachment() : base("Attachment") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Attachment");
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public ID ParentId { get => get("ParentId") as ID; set => put("ParentId", value); }
    public Blob Body { get => get("Body") as Blob; set => put("Body", value); }
}

public partial class ContentDocument : SObject
{
    public ContentDocument() : base("ContentDocument") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ContentDocument");
    public string Title { get => TextField("Title"); set => put("Title", value); }
    public string FileExtension { get => TextField("FileExtension"); set => put("FileExtension", value); }
    public ID LatestPublishedVersionId { get => get("LatestPublishedVersionId") as ID; set => put("LatestPublishedVersionId", value); }
}

public partial class ContentVersion : SObject
{
    public ContentVersion() : base("ContentVersion") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ContentVersion");
    public string Title { get => TextField("Title"); set => put("Title", value); }
    public string PathOnClient { get => TextField("PathOnClient"); set => put("PathOnClient", value); }
    public Blob VersionData { get => get("VersionData") as Blob; set => put("VersionData", value); }
}

public partial class QuickText : SObject
{
    public QuickText() : base("QuickText") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("QuickText");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public new string Channel { get => TextField("Channel"); set => put("Channel", value); }
}
public partial class AggregateResultSObject : SObject { public AggregateResultSObject() : base("AggregateResult") { } }

public partial class ApexClass : SObject
{
    public ApexClass() : base("ApexClass") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ApexClass");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string NamespacePrefix { get => TextField("NamespacePrefix"); set => put("NamespacePrefix", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public bool? IsValid { get => CheckboxField("IsValid"); set => put("IsValid", value); }
    public decimal? ApiVersion { get => get("ApiVersion") == null ? null : Convert.ToDecimal(get("ApiVersion")); set => put("ApiVersion", value); }
    public int? LengthWithoutComments { get => get("LengthWithoutComments") == null ? null : Convert.ToInt32(get("LengthWithoutComments")); set => put("LengthWithoutComments", value); }

    private static bool? AsBool(object value)
    {
        if (value is bool flag) return flag;
        return value == null ? false : Convert.ToBoolean(value);
    }
}

public partial class ApexTrigger : SObject
{
    public ApexTrigger() : base("ApexTrigger") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ApexTrigger");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string NamespacePrefix { get => TextField("NamespacePrefix"); set => put("NamespacePrefix", value); }
    public string TableEnumOrId { get => TextField("TableEnumOrId"); set => put("TableEnumOrId", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public bool? IsValid { get => CheckboxField("IsValid"); set => put("IsValid", value); }
    public decimal? ApiVersion { get => get("ApiVersion") == null ? null : Convert.ToDecimal(get("ApiVersion")); set => put("ApiVersion", value); }
    public string Body { get => TextField("Body"); set => put("Body", value); }
    public int? LengthWithoutComments { get => get("LengthWithoutComments") == null ? null : Convert.ToInt32(get("LengthWithoutComments")); set => put("LengthWithoutComments", value); }

    private static bool? AsBool(object value)
    {
        if (value is bool flag) return flag;
        return value == null ? false : Convert.ToBoolean(value);
    }
}

public partial class ApexPage : SObject
{
    public ApexPage() : base("ApexPage") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("ApexPage");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string MasterLabel { get => TextField("MasterLabel"); set => put("MasterLabel", value); }
    public string NamespacePrefix { get => TextField("NamespacePrefix"); set => put("NamespacePrefix", value); }
    public string ControllerType { get => TextField("ControllerType"); set => put("ControllerType", value); }
    public string ControllerKey { get => TextField("ControllerKey"); set => put("ControllerKey", value); }
    public decimal? ApiVersion { get => get("ApiVersion") == null ? null : Convert.ToDecimal(get("ApiVersion")); set => put("ApiVersion", value); }
    public string Markup { get => TextField("Markup"); set => put("Markup", value); }
}

public partial class AsyncApexJob : SObject
{
    public AsyncApexJob() : base("AsyncApexJob") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("AsyncApexJob");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public string JobType { get => TextField("JobType"); set => put("JobType", value); }
    public ID ApexClassId { get => get("ApexClassId") as ID; set => put("ApexClassId", value); }
    public ID CronTriggerId { get => get("CronTriggerId") as ID; set => put("CronTriggerId", value); }
    public string MethodName { get => TextField("MethodName"); set => put("MethodName", value); }
    public string ExtendedStatus { get => TextField("ExtendedStatus"); set => put("ExtendedStatus", value); }
    public int? JobItemsProcessed { get => get("JobItemsProcessed") == null ? null : Convert.ToInt32(get("JobItemsProcessed")); set => put("JobItemsProcessed", value); }
    public int? TotalJobItems { get => get("TotalJobItems") == null ? null : Convert.ToInt32(get("TotalJobItems")); set => put("TotalJobItems", value); }
    public int? NumberOfErrors { get => get("NumberOfErrors") == null ? null : Convert.ToInt32(get("NumberOfErrors")); set => put("NumberOfErrors", value); }
    public Datetime CompletedDate { get => get("CompletedDate") as Datetime; set => put("CompletedDate", value); }
    public SObject ApexClass { get => getSObject("ApexClass"); set => AssignParent("ApexClass", value); }
}

public partial class CronTrigger : SObject
{
    public CronTrigger() : base("CronTrigger") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("CronTrigger");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public ID CronJobDetailId { get => get("CronJobDetailId") as ID; set => put("CronJobDetailId", value); }
    public string State { get => TextField("State"); set => put("State", value); }
    public Datetime NextFireTime { get => get("NextFireTime") as Datetime; set => put("NextFireTime", value); }
    public Datetime PreviousFireTime { get => get("PreviousFireTime") as Datetime; set => put("PreviousFireTime", value); }
    public Datetime StartTime { get => get("StartTime") as Datetime; set => put("StartTime", value); }
    public Datetime EndTime { get => get("EndTime") as Datetime; set => put("EndTime", value); }
    public string CronExpression { get => TextField("CronExpression"); set => put("CronExpression", value); }
    public string TimeZoneSidKey { get => TextField("TimeZoneSidKey"); set => put("TimeZoneSidKey", value); }
    public int? TimesTriggered { get => get("TimesTriggered") == null ? null : Convert.ToInt32(get("TimesTriggered")); set => put("TimesTriggered", value); }
    public SObject CronJobDetail { get => getSObject("CronJobDetail"); set => AssignParent("CronJobDetail", value); }
}

public partial class CronJobDetail : SObject
{
    public CronJobDetail() : base("CronJobDetail") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("CronJobDetail");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string JobType { get => TextField("JobType"); set => put("JobType", value); }
}

public partial class UserLicense : SObject
{
    public UserLicense() : base("UserLicense") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("UserLicense");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string LicenseDefinitionKey { get => TextField("LicenseDefinitionKey"); set => put("LicenseDefinitionKey", value); }
    public new string Status { get => TextField("Status"); set => put("Status", value); }
    public int? TotalLicenses { get => get("TotalLicenses") == null ? null : Convert.ToInt32(get("TotalLicenses")); set => put("TotalLicenses", value); }
    public int? UsedLicenses { get => get("UsedLicenses") == null ? null : Convert.ToInt32(get("UsedLicenses")); set => put("UsedLicenses", value); }
}

public partial class BusinessHours : SObject
{
    public BusinessHours() : base("BusinessHours") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("BusinessHours");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public bool? IsDefault { get => CheckboxField("IsDefault"); set => put("IsDefault", value); }
    public bool? IsActive { get => CheckboxField("IsActive"); set => put("IsActive", value); }
    public string TimeZoneSidKey { get => TextField("TimeZoneSidKey"); set => put("TimeZoneSidKey", value); }
    public Time SundayStartTime { get => AsTime(get("SundayStartTime")); set => put("SundayStartTime", value); }
    public Time SundayEndTime { get => AsTime(get("SundayEndTime")); set => put("SundayEndTime", value); }
    public Time MondayStartTime { get => AsTime(get("MondayStartTime")); set => put("MondayStartTime", value); }
    public Time MondayEndTime { get => AsTime(get("MondayEndTime")); set => put("MondayEndTime", value); }
    public Time TuesdayStartTime { get => AsTime(get("TuesdayStartTime")); set => put("TuesdayStartTime", value); }
    public Time TuesdayEndTime { get => AsTime(get("TuesdayEndTime")); set => put("TuesdayEndTime", value); }
    public Time WednesdayStartTime { get => AsTime(get("WednesdayStartTime")); set => put("WednesdayStartTime", value); }
    public Time WednesdayEndTime { get => AsTime(get("WednesdayEndTime")); set => put("WednesdayEndTime", value); }
    public Time ThursdayStartTime { get => AsTime(get("ThursdayStartTime")); set => put("ThursdayStartTime", value); }
    public Time ThursdayEndTime { get => AsTime(get("ThursdayEndTime")); set => put("ThursdayEndTime", value); }
    public Time FridayStartTime { get => AsTime(get("FridayStartTime")); set => put("FridayStartTime", value); }
    public Time FridayEndTime { get => AsTime(get("FridayEndTime")); set => put("FridayEndTime", value); }
    public Time SaturdayStartTime { get => AsTime(get("SaturdayStartTime")); set => put("SaturdayStartTime", value); }
    public Time SaturdayEndTime { get => AsTime(get("SaturdayEndTime")); set => put("SaturdayEndTime", value); }
    [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)] public static bool isWithin(ID businessHoursId, Datetime target) => BusinessHoursRuntime.IsWithin(businessHoursId, target);
    public static bool isWithin(string businessHoursId, Datetime target) => isWithin(businessHoursId == null ? null : ID.valueOf(businessHoursId), target);
    [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)] public static Datetime add(ID businessHoursId, Datetime startDate, long intervalMilliseconds) => BusinessHoursRuntime.Add(businessHoursId, startDate, intervalMilliseconds);
    public static Datetime add(string businessHoursId, Datetime startDate, long intervalMilliseconds) => add(businessHoursId == null ? null : ID.valueOf(businessHoursId), startDate, intervalMilliseconds);
    [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)] public static Datetime addGmt(ID businessHoursId, Datetime startDate, long intervalMilliseconds) => BusinessHoursRuntime.Wide24DAddGmt(businessHoursId, startDate, intervalMilliseconds);
    public static Datetime addGmt(string businessHoursId, Datetime startDate, long intervalMilliseconds) => addGmt(businessHoursId, startDate, intervalMilliseconds);
    [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)] public static long diff(ID businessHoursId, Datetime startDate, Datetime endDate) => BusinessHoursRuntime.Diff(businessHoursId, startDate, endDate);
    public static long diff(string businessHoursId, Datetime startDate, Datetime endDate) => diff(businessHoursId == null ? null : ID.valueOf(businessHoursId), startDate, endDate);
    [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)] public static Datetime nextStartDate(ID businessHoursId, Datetime target) => BusinessHoursRuntime.NextStartDate(businessHoursId, target);
    public static Datetime nextStartDate(string businessHoursId, Datetime target) => nextStartDate(businessHoursId == null ? null : ID.valueOf(businessHoursId), target);
    public static Datetime add(ID businessHoursId, Datetime startDate, long? intervalMilliseconds) => BusinessHoursRuntime.Wide24DAdd(businessHoursId, startDate, intervalMilliseconds);
    public static Datetime addGmt(ID businessHoursId, Datetime startDate, long? intervalMilliseconds) => BusinessHoursRuntime.Wide24DAddGmt(businessHoursId, startDate, intervalMilliseconds);
    public static ID defaultHours() => ID.valueOf("01m000000000001");

    private static bool? AsBool(object value)
    {
        if (value is bool flag) return flag;
        return value == null ? false : Convert.ToBoolean(value);
    }

    private static Time AsTime(object value)
    {
        if (value is Time time) return time;
        if (value is string text && !string.IsNullOrWhiteSpace(text))
        {
            var trimmed = text.Trim().TrimEnd('Z');
            var parts = trimmed.Split(':', '.');
            if (parts.Length >= 2 &&
                int.TryParse(parts[0], out var hour) &&
                int.TryParse(parts[1], out var minute))
            {
                var second = parts.Length > 2 && int.TryParse(parts[2], out var parsedSecond) ? parsedSecond : 0;
                var millisecond = parts.Length > 3 && int.TryParse(parts[3], out var parsedMs) ? parsedMs : 0;
                return Time.newInstance(hour, minute, second, millisecond);
            }
        }

        return null;
    }
}

public partial class Holiday : SObject
{
    public Holiday() : base("Holiday") { }
    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("Holiday");
    public static Apex.System.SObjectType getSObjectType() => SObjectType;
    public new string Name { get => TextField("Name"); set => put("Name", value); }
    public string Description { get => TextField("Description"); set => put("Description", value); }
    public Date ActivityDate { get => AsDate(get("ActivityDate")); set => put("ActivityDate", value); }
    public bool? IsAllDay { get => CheckboxField("IsAllDay"); set => put("IsAllDay", value); }
    public int? StartTimeInMinutes { get => AsInt(get("StartTimeInMinutes")); set => put("StartTimeInMinutes", value); }
    public int? EndTimeInMinutes { get => AsInt(get("EndTimeInMinutes")); set => put("EndTimeInMinutes", value); }
    public bool? IsRecurrence { get => CheckboxField("IsRecurrence"); set => put("IsRecurrence", value); }
    public string RecurrenceType { get => TextField("RecurrenceType"); set => put("RecurrenceType", value); }
    public int? RecurrenceInterval { get => AsInt(get("RecurrenceInterval")); set => put("RecurrenceInterval", value); }
    public int? RecurrenceDayOfMonth { get => AsInt(get("RecurrenceDayOfMonth")); set => put("RecurrenceDayOfMonth", value); }
    public int? RecurrenceDayOfWeekMask { get => AsInt(get("RecurrenceDayOfWeekMask")); set => put("RecurrenceDayOfWeekMask", value); }
    public string RecurrenceInstance { get => TextField("RecurrenceInstance"); set => put("RecurrenceInstance", value); }
    public string RecurrenceMonthOfYear { get => TextField("RecurrenceMonthOfYear"); set => put("RecurrenceMonthOfYear", value); }
    public Date RecurrenceStartDate { get => AsDate(get("RecurrenceStartDate")); set => put("RecurrenceStartDate", value); }
    public Date RecurrenceEndDateOnly { get => AsDate(get("RecurrenceEndDateOnly")); set => put("RecurrenceEndDateOnly", value); }
    public Date NextOccurrenceDate { get => AsDate(get("NextOccurrenceDate")); set => put("NextOccurrenceDate", value); }

    private static bool? AsBool(object value)
    {
        if (value is bool flag) return flag;
        return value == null ? false : Convert.ToBoolean(value);
    }

    private static int? AsInt(object value)
    {
        if (value == null) return null;
        return Convert.ToInt32(value);
    }

    private static Date AsDate(object value)
    {
        if (value is Date date) return date;
        if (value is Datetime datetime) return datetime.date();
        if (value is global::System.DateTime net) return new Date(net);
        if (value is string text && !string.IsNullOrWhiteSpace(text)) return Date.valueOf(text);
        return null;
    }
}
