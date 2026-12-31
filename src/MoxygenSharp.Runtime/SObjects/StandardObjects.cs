using Apex.System;

namespace Apex.SObjects;

public class Account : SObject { public Account() : base("Account") { } public string Name { get => get("Name") as string; set => put("Name", value); } }
public class Contact : SObject { public Contact() : base("Contact") { } public string LastName { get => get("LastName") as string; set => put("LastName", value); } public string FirstName { get => get("FirstName") as string; set => put("FirstName", value); } public string Email { get => get("Email") as string; set => put("Email", value); } }
public class Opportunity : SObject { public Opportunity() : base("Opportunity") { } public string Name { get => get("Name") as string; set => put("Name", value); } }
public class Lead : SObject { public Lead() : base("Lead") { } }
public class Case : SObject { public Case() : base("Case") { } }
public class User : SObject { public User() : base("User") { } }
public class Organization : SObject { public Organization() : base("Organization") { } public int FiscalYearStartMonth { get => Convert.ToInt32(get("FiscalYearStartMonth") ?? 1); set => put("FiscalYearStartMonth", value); } public new static SObjectType getSObjectType() => SchemaCatalog.GetType("Organization"); }
public class Task : SObject { public Task() : base("Task") { } }
public class Event : SObject { public Event() : base("Event") { } }
public class Campaign : SObject { public Campaign() : base("Campaign") { } }
public class Product2 : SObject { public Product2() : base("Product2") { } }
public class Pricebook2 : SObject { public Pricebook2() : base("Pricebook2") { } }
public class Order : SObject { public Order() : base("Order") { } }
public class Asset : SObject { public Asset() : base("Asset") { } }
public class Contract : SObject { public Contract() : base("Contract") { } }
public class RecordType : SObject { public RecordType() : base("RecordType") { } }
public class Profile : SObject { public Profile() : base("Profile") { } }
public class UserRole : SObject { public UserRole() : base("UserRole") { } }
public class Group : SObject { public Group() : base("Group") { } }
public class Name : SObject { public Name() : base("Name") { } public new static SObjectType getSObjectType() => SchemaCatalog.GetType("Name"); }
public class StaticResource : SObject { public StaticResource() : base("StaticResource") { } public Blob Body { get => get("Body") as Blob; set => put("Body", value); } public Blob body { get => Body; set => Body = value; } }
public class AggregateResultSObject : SObject { public AggregateResultSObject() : base("AggregateResult") { } }
