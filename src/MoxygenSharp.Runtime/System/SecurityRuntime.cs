using System.Text.RegularExpressions;
using System.Xml.Linq;
using Apex.SObjects;

namespace Apex.System;

internal enum AccessOp { Read, Create, Edit, Delete }

[Flags]
internal enum Crud { None = 0, Read = 1, Create = 2, Edit = 4, Delete = 8, ViewAll = 16, ModifyAll = 32, All = 15 }

// Effective user for System.runAs and the object and field permissions that
// user holds. Permissions come from profile and permission set metadata and
// are stored as ObjectPermissions and FieldPermissions rows.
public static partial class SecurityRuntime
{
    public static readonly ID DefaultUserId = ID.valueOf("005000000000001");
    public static readonly ID AdminProfileId = ID.valueOf("00e000000000001");
    public static readonly ID DefaultRoleId = ID.valueOf("00E000000000001");
    internal const string AdminProfile = "System Administrator";
    internal const string StandardProfile = "Standard User";
    internal const string MarketingProfile = "Marketing User";
    internal const string MinimumProfile = "Minimum Access - Salesforce";

    private sealed partial class Definition
    {
        public string Name;
        public string Label;
        public string Description;
        public bool IsProfile;
        public bool Standard;
        public bool ModifyAllData;
        public bool ViewAllData;
        public readonly Dictionary<string, Crud> Objects = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Crud> Fields = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> CustomPermissions = new();
        public readonly HashSet<string> UserPermissions = new(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed partial class Grant
    {
        public bool Full;
        public bool ViewAllData;
        public readonly Dictionary<string, Crud> Objects = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Crud> Fields = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Dictionary<string, Definition> Definitions = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<ID, Definition> BySet = new();
    private static readonly Regex SetupQuery = new(@"(?<![\w])(Profile|PermissionSet|PermissionSetGroup|PermissionSetAssignment|ObjectPermissions|FieldPermissions|ObjectPerms|FieldPerms|SetupEntityAccess)(?![\w])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static SObject current;
    private static int suspended;
    private static ID sentinel;

    // ---------- Metadata ----------

    public static void Register(string name, bool isProfile, string xml)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(xml)) return;
        var root = XDocument.Parse(xml).Root;
        if (root == null) return;
        var definition = new Definition { Name = isProfile ? ProfileName(name) : name, IsProfile = isProfile };
        definition.Label = Text(root, "label") ?? definition.Name;
        definition.Description = Text(root, "description");
        definition.Standard = isProfile && (definition.Name == StandardProfile || definition.Name == MarketingProfile);
        if (definition.Standard) AddStandardGrants(definition);

        foreach (var node in root.Elements())
        {
            switch (node.Name.LocalName)
            {
                case "objectPermissions":
                {
                    var target = Text(node, "object");
                    if (target == null) break;
                    var crud = Crud.None;
                    if (Flag(node, "allowRead")) crud |= Crud.Read;
                    if (Flag(node, "allowCreate")) crud |= Crud.Create;
                    if (Flag(node, "allowEdit")) crud |= Crud.Edit;
                    if (Flag(node, "allowDelete")) crud |= Crud.Delete;
                    if (Flag(node, "viewAllRecords")) crud |= Crud.ViewAll;
                    if (Flag(node, "modifyAllRecords")) crud |= Crud.ModifyAll;
                    definition.Objects[target] = Normalize(crud);
                    break;
                }
                case "fieldPermissions":
                {
                    var field = Text(node, "field");
                    if (field == null || !field.Contains('.')) break;
                    var crud = Flag(node, "editable") ? Crud.Read | Crud.Edit : Flag(node, "readable") ? Crud.Read : Crud.None;
                    foreach (var target in ExpandField(field)) definition.Fields[target] = crud;
                    break;
                }
                case "userPermissions":
                    if (!Flag(node, "enabled")) break;
                    var permission = Text(node, "name");
                    if (permission != null) definition.UserPermissions.Add(permission);
                    if (string.Equals(permission, "ModifyAllData", StringComparison.OrdinalIgnoreCase)) definition.ModifyAllData = true;
                    if (string.Equals(permission, "ViewAllData", StringComparison.OrdinalIgnoreCase)) definition.ViewAllData = true;
                    break;
                case "customPermissions":
                    if (Flag(node, "enabled") && Text(node, "name") is { } custom) definition.CustomPermissions.Add(custom);
                    break;
            }
        }

        ReadPrincipalAccess(definition.Name, isProfile, root);
        ReadClassAccess(definition.Name, isProfile, root);
        ReadWide7Access(definition, root);
        Definitions[(isProfile ? "P:" : "S:") + definition.Name] = definition;
        sentinel = null;
    }

    private static string ProfileName(string file)
    {
        var name = Uri.UnescapeDataString(file);
        return name.ToLowerInvariant() switch
        {
            "admin" or "system_administrator" => AdminProfile,
            "standard" => StandardProfile,
            "marketingprofile" => MarketingProfile,
            _ => name
        };
    }

    private static string Text(XElement node, string name)
    {
        var value = node.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static bool Flag(XElement node, string name) => string.Equals(Text(node, name), "true", StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> ExpandField(string field)
    {
        if (field.StartsWith("Activity.", StringComparison.OrdinalIgnoreCase))
        {
            var rest = field.Substring("Activity".Length);
            yield return "Task" + rest;
            yield return "Event" + rest;
            yield break;
        }

        yield return field;
    }

    private static Crud Normalize(Crud crud)
    {
        if ((crud & Crud.ModifyAll) != 0) crud |= Crud.Read | Crud.Edit | Crud.Delete | Crud.ViewAll;
        if ((crud & Crud.Delete) != 0) crud |= Crud.Edit;
        if (crud != Crud.None) crud |= Crud.Read;
        return crud;
    }

    // ---------- runAs ----------

    public static IDisposable RunAs(SObject user)
    {
        var previous = current;
        if (user == null) throw new NullPointerException("Attempt to de-reference a null object");
        CheckRunAsUser(user);
        // The platform saves a user that runAs receives without an Id.
        if (user.Id == null && user.ApiName == "User" && (user.Peek("ProfileId") != null || user.HasAssignedParents) && LocalDatabase.InsertHandler != null)
        {
            try { current = null; StandardRecordDefaults.Lenient(() => Database.insert(user)); Limits.recordDml(0); }
            catch (global::System.Exception) { }
            finally { current = previous; }
            CheckActive(user.Id);
        }
        else Limits.recordDml(0);
        if (user.Id != null)
        {
            if (user.Id == DefaultUserId) current = null;
            else
            {
                var stored = Stored(user.Id);
                current = stored ?? user;
            }
        }

        UserClock.Use(IsAutomatedProcess ? null : UserText("TimeZoneSidKey", null));
        return new Scope(() => { current = previous; UserClock.Use(IsAutomatedProcess ? null : UserText("TimeZoneSidKey", null)); });
    }

    public static void Reset()
    {
        current = null;
        SharingRuntime.Reset();
        UserClock.Use(null);
        sentinel = null;
        suspended = 0;
        BySet.Clear();
    }

    private sealed class Scope : IDisposable
    {
        private Action exit;
        public Scope(Action exit) { this.exit = exit; }
        public void Dispose() { exit?.Invoke(); exit = null; }
    }

    private static SObject User => current == null ? null : Stored(current.Id) ?? current;

    internal static ID UserId => current?.Id ?? DefaultUserId;
    internal static ID ProfileId => current == null ? AdminProfileId : DataCompatRuntime.AsId(User.Peek("ProfileId"));
    internal static ID RoleId => current == null ? DefaultRoleId : DataCompatRuntime.AsId(User.Peek("UserRoleId"));

    internal static string UserText(string field, string fallback, string missing = null) =>
        current == null ? fallback : Convert.ToString(User.Peek(field)) is { Length: > 0 } text ? text : missing;

    internal static string UserName()
    {
        if (current == null) return "Local User";
        var name = UserText("Name", null);
        if (name != null) return name;
        return string.Join(" ", new[] { UserText("FirstName", null), UserText("LastName", null) }.Where(p => p != null));
    }

    // The in-memory engine reads describe flags and must see system-mode values.
    // Its reads of fields a query left out are exempt from the unqueried-field check.
    internal static bool InEngine => engineDepth > 0;
    private static int engineDepth;

    public static Func<A, B, R> Engine<A, B, R>(Func<A, B, R> handler) => (a, b) =>
    {
        engineDepth++;
        try
        {
            if (current == null) return handler(a, b);
            suspended++;
            try { return handler(a, b); }
            finally { suspended--; }
        }
        finally { engineDepth--; }
    };

    // ---------- Seeding ----------

    public static bool IsPermissionObject(SObject record) => record?.ApiName is "ObjectPermissions" or "FieldPermissions" or "PermissionSet" or "PermissionSetAssignment";

    public static bool PrepareQuery(string query)
    {
        PrepareAutomatedProcess(query);
        PrepareOrgGroup(query);
        if (query == null || query.IndexOf('p') < 0 && query.IndexOf('P') < 0 || !SetupQuery.IsMatch(query)) return false;
        Seed();
        SeedNamedProfiles(query);
        DropExpiredAssignments(query);
        return true;
    }

    internal static void AddProfileSet(HashSet<string> sets)
    {
        if (current == null || ProfileId is not { } profile) return;
        Seed();
        foreach (var set in All("PermissionSet"))
        {
            if (DataCompatRuntime.AsId(set.get("ProfileId")) == profile) sets.Add(set.Id.to15());
        }
    }

    internal static void Seed()
    {
        if (LocalDatabase.StoreHandler == null) return;
        if (sentinel != null && Stored(sentinel) != null) return;
        BySet.Clear();

        var profiles = new List<Definition>
        {
            Find("P:" + AdminProfile) ?? new Definition { Name = AdminProfile, Label = AdminProfile, IsProfile = true },
            Find("P:" + StandardProfile) ?? StandardDefinition(),
            Find("P:" + MinimumProfile) ?? new Definition { Name = MinimumProfile, Label = MinimumProfile, IsProfile = true }
        };
        profiles.Add(Find("P:" + MarketingProfile) ?? StandardDefinition(MarketingProfile));
        profiles.AddRange(Definitions.Values.Where(d => d.IsProfile && !profiles.Any(p => Same(p.Name, d.Name))).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase));
        if (Find("P:Read Only") == null) profiles.Add(ReadOnlyDefinition());
        var sets = Definitions.Values.Where(d => !d.IsProfile).OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase).ToList();

        var ids = new Dictionary<string, int>();
        ID Next(string prefix)
        {
            ids[prefix] = ids.TryGetValue(prefix, out var n) ? n + 1 : 1;
            return ID.valueOf(prefix + "SEC" + ids[prefix].ToString("000000000"));
        }

        Dictionary<string, ID> custom = null;
        if (profiles.Concat(sets).Any(d => d.CustomPermissions.Count > 0))
        {
            sentinel = ID.valueOf("0PSSEC000000001");
            if (Stored(sentinel) == null) LocalDatabase.StoreHandler(new PermissionSet { Id = sentinel, Name = "X" + AdminProfileId });
            LocalDatabase.QueryHandler?.Invoke("SELECT Id FROM CustomPermission LIMIT 1", new Map<string, object>());
            custom = new Dictionary<string, ID>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in All("CustomPermission")) custom[Convert.ToString(row.get("DeveloperName")) ?? ""] = row.Id;
        }

        void Emit(Definition d, ID profile)
        {
            var set = new PermissionSet
            {
                Id = Next("0PS"),
                Name = profile != null ? "X" + profile.to15() : d.Name,
                Label = profile != null ? "X" + profile.to15() : d.Label,
                IsOwnedByProfile = profile != null,
                PermissionsModifyAllData = d.ModifyAllData || Same(d.Name, AdminProfile) && d.IsProfile,
                PermissionsViewAllData = d.ViewAllData || d.ModifyAllData || Same(d.Name, AdminProfile) && d.IsProfile
            };
            set.put("Type", profile != null ? "Profile" : "Regular");
            set.put("IsCustom", profile == null);
            if (profile != null) set.ProfileId = profile;
            if (d.Description != null) set.Description = d.Description;
            LocalDatabase.StoreHandler(set);
            sentinel ??= set.Id;
            BySet[set.Id] = d;

            // The admin's access is implicit, but queries over ObjectPermissions expect its rows.
            var objects = d.Objects;
            if (d.IsProfile && Same(d.Name, AdminProfile))
            {
                objects = new Dictionary<string, Crud>(d.Objects, StringComparer.OrdinalIgnoreCase);
                foreach (var name in StandardDefinition().Objects.Keys) objects[name] = Crud.All | Crud.ViewAll | Crud.ModifyAll;
            }
            foreach (var (target, crud) in objects)
            {
                if (crud == Crud.None) continue;
                LocalDatabase.StoreHandler(new ObjectPermissions
                {
                    Id = Next("110"), ParentId = set.Id, SobjectType = Canonical(target),
                    PermissionsRead = crud.HasFlag(Crud.Read), PermissionsCreate = crud.HasFlag(Crud.Create),
                    PermissionsEdit = crud.HasFlag(Crud.Edit), PermissionsDelete = crud.HasFlag(Crud.Delete),
                    PermissionsViewAllRecords = crud.HasFlag(Crud.ViewAll), PermissionsModifyAllRecords = crud.HasFlag(Crud.ModifyAll)
                });
            }

            foreach (var (field, crud) in d.Fields)
            {
                if (crud == Crud.None) continue;
                var dot = field.IndexOf('.');
                var target = Canonical(field.Substring(0, dot));
                var name = field.Substring(dot + 1);
                name = FieldOf(target, name)?.getName() ?? name;
                LocalDatabase.StoreHandler(new FieldPermissions
                {
                    Id = Next("01k"), ParentId = set.Id, SobjectType = target, Field = target + "." + name,
                    PermissionsRead = true, PermissionsEdit = crud.HasFlag(Crud.Edit)
                });
            }

            foreach (var permission in d.CustomPermissions)
            {
                if (custom != null && custom.TryGetValue(permission, out var id))
                {
                    LocalDatabase.StoreHandler(new SetupEntityAccess { Id = Next("0J0"), ParentId = set.Id, SetupEntityId = id, SetupEntityType = "CustomPermission" });
                }
            }
        }

        sentinel = ID.valueOf("0PSSEC000000001");
        for (var i = 0; i < profiles.Count; i++)
        {
            var id = ID.valueOf("00e" + (i + 1).ToString("000000000000"));
            if (i > 0)
            {
                var added = new Profile { Id = id, Name = profiles[i].Name, DeveloperName = Regex.Replace(profiles[i].Name, @"\W+", "_").Trim('_') };
                added.put("UserType", ProfileUserType(profiles[i].Name));
                LocalDatabase.StoreHandler(added);
            }

            Emit(profiles[i], id);
        }

        foreach (var set in sets) Emit(set, null);
        emitProfile = Emit;
        RecipesCompat.SeedGroups(BySet.Where(p => !p.Value.IsProfile).ToDictionary(p => p.Value.Name, p => p.Key, StringComparer.OrdinalIgnoreCase));
    }

    private static Definition Find(string key) => Definitions.TryGetValue(key, out var d) ? d : null;

    private static Definition StandardDefinition(string name = StandardProfile)
    {
        var d = new Definition { Name = name, Label = name, IsProfile = true, Standard = true };
        AddStandardGrants(d);
        return d;
    }

    // Approximation of the built-in Standard User profile.
    private static void AddStandardGrants(Definition d)
    {
        foreach (var name in new[] { "Account", "Contact", "Lead", "Opportunity", "Case", "Asset", "Contract", "Order", "Quote", "Document" }) d.Objects[name] = Crud.All;
        foreach (var name in new[] { "Campaign", "Product2", "Pricebook2", "Solution" }) d.Objects[name] = Crud.Read;
        foreach (var field in new[] { "ExternalIdentifier", "DigitalAssetStatus", "Uuid", "ManufactureDate", "ProductFamily", "LocationId" }) d.Fields["Asset." + field] = Crud.None;
        if (d.Name != MarketingProfile) return;
        d.Objects["Case"] = Crud.Read;
        d.Objects["Campaign"] = Crud.All;
        d.Fields["Account.Tradestyle"] = Crud.None;
    }

    // ---------- Evaluation ----------

    // Null means unrestricted.
    internal static Grant Current()
    {
        if (current == null || suspended > 0) return null;
        var grant = Compute();
        return grant.Full ? null : grant;
    }

    internal static Grant ForUser(ID user)
    {
        var previous = current;
        var depth = suspended;
        // The engine suspends enforcement, but UserRecordAccess still reports the named user's access.
        suspended = 0;
        current = user == DefaultUserId ? null : Stored(user);
        try { return Current(); }
        finally { current = previous; suspended = depth; }
    }

    private static Grant Compute()
    {
        var grant = new Grant();
        var profile = ProfileId;
        if (IsAutomatedProcess) { grant.Full = true; return grant; }
        // Users created without a profile keep the historical full access.
        if (profile == null || profile == AdminProfileId) { grant.Full = true; return grant; }
        Seed();
        if (Same(Convert.ToString(Stored(profile)?.get("Name")), AdminProfile)) { grant.Full = true; return grant; }

        var sets = new HashSet<ID>();
        foreach (var set in All("PermissionSet"))
        {
            if (DataCompatRuntime.AsId(set.get("ProfileId")) == profile) sets.Add(set.Id);
        }

        foreach (var row in All("PermissionSetAssignment"))
        {
            if (!Expired(row) && DataCompatRuntime.AsId(row.get("AssigneeId")) == current.Id && DataCompatRuntime.AsId(row.get("PermissionSetId")) is { } id)
            {
                sets.Add(id);
                ExpandGroup(grant, id, sets);
            }
        }

        if (grant.Full) return grant;
        var standard = false;
        Definition standardDefinition = null;
        foreach (var id in sets)
        {
            var set = Stored(id);
            if (set == null) continue;
            if (IsTrue(set, "PermissionsModifyAllData")) { grant.Full = true; HoldModifyAllData(grant); }
            if (IsTrue(set, "PermissionsViewAllData")) grant.ViewAllData = true;
            if (BySet.TryGetValue(id, out var d) && d.Standard) { standard = true; standardDefinition = d; }
            AddWide7Access(grant, set, d);
        }

        foreach (var row in All("ObjectPermissions"))
        {
            if (!sets.Contains(DataCompatRuntime.AsId(row.get("ParentId")))) continue;
            var target = LocalPermission(row.get("SobjectType"));
            if (string.IsNullOrEmpty(target)) continue;
            var crud = Crud.None;
            if (IsTrue(row, "PermissionsRead")) crud |= Crud.Read;
            if (IsTrue(row, "PermissionsCreate")) crud |= Crud.Create;
            if (IsTrue(row, "PermissionsEdit")) crud |= Crud.Edit;
            if (IsTrue(row, "PermissionsDelete")) crud |= Crud.Delete;
            if (IsTrue(row, "PermissionsViewAllRecords")) crud |= Crud.ViewAll;
            if (IsTrue(row, "PermissionsModifyAllRecords")) crud |= Crud.ModifyAll;
            grant.Objects[target] = (grant.Objects.TryGetValue(target, out var old) ? old : Crud.None) | Normalize(crud);
        }

        if (standard)
        {
            foreach (var target in Permissioned.Concat(Inherited.Keys).Concat(new[] { "Task", "Event" }))
            {
                foreach (var token in SchemaCatalog.GetType(target).getDescribe().fields.getMap().Values)
                {
                    var field = token.getDescribe();
                    if (field.isCustom() || !IsPermissionable(target, field)) continue;
                    var key = target + "." + PermissionName(field.getName());
                    if (!standardDefinition.Fields.ContainsKey(key)) grant.Fields[key] = Crud.Read | Crud.Edit;
                }
            }
        }

        foreach (var row in All("FieldPermissions"))
        {
            if (!sets.Contains(DataCompatRuntime.AsId(row.get("ParentId")))) continue;
            var field = LocalPermission(row.get("Field"));
            if (string.IsNullOrEmpty(field)) continue;
            var crud = IsTrue(row, "PermissionsEdit") ? Crud.Read | Crud.Edit : IsTrue(row, "PermissionsRead") ? Crud.Read : Crud.None;
            foreach (var key in ExpandField(field))
            {
                grant.Fields[key] = (grant.Fields.TryGetValue(key, out var old) ? old : Crud.None) | crud;
            }
        }

        if (grant.ModifyAllData) OpenModifyAllData(grant);

        return grant;
    }

    // Standard objects governed by ObjectPermissions.
    private static readonly HashSet<string> Permissioned = new(StringComparer.OrdinalIgnoreCase)
    {
        "Account", "Contact", "Opportunity", "Lead", "Case", "Campaign", "Product2", "Pricebook2", "Order", "Asset",
        "Contract", "Quote", "WorkOrder", "Entitlement", "Solution", "ServiceContract", "Document", "QuickText"
    };

    // Child objects whose access follows a parent object.
    private static readonly Dictionary<string, string> Inherited = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PricebookEntry"] = "Pricebook2", ["OpportunityLineItem"] = "Opportunity", ["OpportunityContactRole"] = "Opportunity",
        ["OpportunityTeamMember"] = "Opportunity", ["OpportunityCompetitor"] = "Opportunity", ["OpportunityHistory"] = "Opportunity",
        ["Partner"] = "Opportunity", ["OrderItem"] = "Order", ["CaseComment"] = "Case", ["CaseContactRole"] = "Case",
        ["CaseTeamMember"] = "Case", ["EmailMessage"] = "Case", ["CampaignMember"] = "Campaign", ["CampaignMemberStatus"] = "Campaign",
        ["AccountContactRelation"] = "Account", ["AccountContactRole"] = "Account", ["AccountTeamMember"] = "Account",
        ["QuoteLineItem"] = "Quote", ["QuoteDocument"] = "Quote", ["ContractLineItem"] = "ServiceContract", ["AssetRelationship"] = "Asset"
    };

    // Setup objects that non-administrators may read but not change.
    private static readonly HashSet<string> ReadOnlySetup = new(StringComparer.OrdinalIgnoreCase)
    {
        "User", "Organization", "RecordType", "Profile", "UserRole", "Group", "GroupMember", "PermissionSet", "PermissionSetAssignment",
        "ObjectPermissions", "FieldPermissions", "CustomPermission", "SetupEntityAccess", "StaticResource", "ApexClass", "ApexTrigger",
        "ApexPage", "AsyncApexJob", "UserLicense", "BusinessHours", "Holiday", "ProcessDefinition", "ProcessNode"
    };

    private static bool Governed(string name) =>
        Permissioned.Contains(name) || EventBusRuntime.IsEvent(name) || (name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(SchemaCatalog.GetCustomSettingsType(name)));

    internal static Crud ObjectAccess(Grant grant, string name)
    {
        if (grant == null || string.IsNullOrEmpty(name)) return Crud.All;
        if (grant.Objects.TryGetValue(name, out var crud)) return crud;
        if (Inherited.TryGetValue(name, out var parent))
        {
            var inherited = ObjectAccess(grant, parent);
            return (inherited & Crud.Edit) != 0 ? Crud.All : inherited & Crud.Read;
        }

        if (grant.ModifyAllData && Wide19DAccess(grant, name) is { } open) return open;
        if (Governed(name)) return grant.ViewAllData ? Crud.Read | Crud.ViewAll : Crud.None;
        if (Wide17DAccess(grant, name) is { } admin) return admin;
        if (ExtraAccess(grant, name) is { } extra) return extra;
        return ReadOnlySetup.Contains(name) ? Crud.Read : Crud.All;
    }

    private static Crud Bit(AccessOp op) => op switch
    {
        AccessOp.Read => Crud.Read, AccessOp.Create => Crud.Create, AccessOp.Edit => Crud.Edit, _ => Crud.Delete
    };

    internal static bool Can(Grant grant, string name, AccessOp op) => grant == null || (ObjectAccess(grant, name) & Bit(op)) != 0;

    internal static bool Can(string name, AccessOp op) => current == null || Can(Effective(), name, op);

    private static readonly HashSet<string> SystemFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "Id", "OwnerId", "RecordTypeId", "CreatedDate", "CreatedById", "LastModifiedDate", "LastModifiedById", "SystemModstamp",
        "IsDeleted", "LastViewedDate", "LastReferencedDate", "LastActivityDate", "MasterRecordId", "Name", "FirstName", "LastName", "MiddleName",
        "Salutation", "Suffix", "CaseNumber", "ContractNumber", "OrderNumber", "WorkOrderNumber", "QuoteNumber", "OrderItemNumber"
    };

    private static readonly HashSet<string> AlwaysGranted = new(StringComparer.OrdinalIgnoreCase)
    {
        "Case.Status", "Case.IsClosed", "Opportunity.IsClosed", "Opportunity.IsWon", "Lead.Status", "Contract.Status", "Task.Subject", "Task.Status", "Task.Priority", "Task.WhatId", "Task.WhoId",
        "Task.AccountId", "Task.CompletedDateTime", "Event.Subject", "Event.WhatId", "Event.WhoId", "Event.AccountId", "Event.Status",
        "Event.CompletedDateTime", "Event.ActivityDate", "OpportunityLineItem.PricebookEntryId", "OpportunityLineItem.Product2Id",
        "OpportunityLineItem.UnitPrice", "OpportunityLineItem.TotalPrice", "OrderItem.PricebookEntryId", "OrderItem.UnitPrice",
        "QuoteLineItem.PricebookEntryId", "QuoteLineItem.UnitPrice", "CampaignMember.LeadId", "CampaignMember.ContactId",
        "PricebookEntry.IsActive", "PricebookEntry.UseStandardPrice", "Product2.IsActive", "Pricebook2.IsActive", "Pricebook2.IsStandard",
        "Lead.IsConverted", "Event.ActivityDateTime", "Event.StartDateTime", "Event.EndDateTime", "Event.DurationInMinutes", "Event.IsAllDayEvent"
    };

    internal static readonly HashSet<string> AuditFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "Id", "CreatedDate", "CreatedById", "LastModifiedDate", "LastModifiedById", "SystemModstamp", "IsDeleted", "LastViewedDate", "LastReferencedDate"
    };

    internal static bool IsPermissionable(string target, DescribeFieldResult field)
    {
        var name = field.getName();
        if (SystemFields.Contains(name) || field.isMasterDetail() || field.Metadata?.Required == true) return false;
        if (field.isCustom() && field.Metadata != null || field.isCustom() && !name.EndsWith("__s", StringComparison.OrdinalIgnoreCase)) return !EventBusRuntime.IsEvent(target) && !target.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(SchemaCatalog.GetCustomSettingsType(target));
        if (!field.InternalNillable || AlwaysGranted.Contains(target + "." + name) || DataCompatRuntime.IsRequiredStandard(target, name)) return false;
        return Governed(target) || Inherited.ContainsKey(target) || Same(target, "Task") || Same(target, "Event");
    }

    private static readonly Regex AddressPart = new(@"^(Billing|Shipping|Mailing|Other|)(Street|City|State|StateCode|PostalCode|Country|CountryCode|Latitude|Longitude|GeocodeAccuracy)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static string PermissionName(string field)
    {
        var m = AddressPart.Match(field);
        return m.Success ? m.Groups[1].Value + "Address" : field;
    }

    internal static bool CanField(Grant grant, DescribeFieldResult field, AccessOp op)
    {
        if (grant == null) return true;
        var target = field.getSObjectType()?.ToString();
        if (target == null) return true;
        if (!Can(grant, target, op)) return false;
        return HasFieldGrant(grant, target, field, op);
    }

    internal static bool HasFieldGrant(Grant grant, string target, DescribeFieldResult field, AccessOp op)
    {
        if (grant != null && Wide17DField(grant, target, field, op) is { } admin) return admin;
        if (grant is { Minimum: true } && Wide19DField(grant, target, field) is { } hidden) return hidden;
        if (grant != null && UserFieldGrant(grant, target, field, op) is { } held) return held;
        if (grant == null || !IsPermissionable(target, field)) return true;
        if (op == AccessOp.Read && grant.ViewAllFields.Count > 0 && grant.ViewAllFields.Contains(target)) return true;
        if (!grant.Fields.TryGetValue(target + "." + field.getName(), out var crud))
        {
            grant.Fields.TryGetValue(target + "." + PermissionName(field.getName()), out crud);
        }

        return (crud & (op == AccessOp.Read ? Crud.Read : Crud.Edit)) != 0;
    }

    internal static bool CanField(DescribeFieldResult field, AccessOp op)
    {
        if (current == null) return true;
        var grant = Effective();
        if (grant == null) return true;
        if (op != AccessOp.Read && AuditFields.Contains(field.getName())) return false;
        return CanField(grant, field, op);
    }

    // ---------- Helpers ----------

    internal static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    internal static string Canonical(string name) => SchemaCatalog.Contains(name) ? SchemaCatalog.GetType(name).ToString() : name;

    internal static DescribeFieldResult FieldOf(string target, string name) =>
        SchemaCatalog.Contains(target) && !string.IsNullOrEmpty(name)
            ? SchemaCatalog.GetType(target).getDescribe().fields.getMap().get(name)?.getDescribe()
            : null;

    private static bool IsTrue(SObject row, string field) => row.get(field) is true || (row.get(field) is string s && Same(s, "true"));

    internal static SObject Stored(ID id)
    {
        if (id == null) return null;
        try { return LocalDatabase.GetById(id); }
        catch (global::System.Exception) { return null; }
    }

    private static IEnumerable<SObject> All(string name) =>
        (LocalDatabase.AllHandler?.Invoke(name) ?? Enumerable.Empty<SObject>()).Where(r => r != null && !r.IsDeleted).ToList();
}
