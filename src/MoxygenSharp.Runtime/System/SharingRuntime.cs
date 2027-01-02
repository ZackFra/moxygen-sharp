using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using Apex.ApexSharp.ApexAttributes;
using AccessLevel = Apex.System.System.AccessLevel;
using ClrType = global::System.Type;

namespace Apex.System;

internal enum ShareLevel { None, Read, Edit, Transfer, Delete, All }

public static partial class SecurityRuntime
{
    internal static bool HasRunAsUser => current != null && suspended == 0;
}

// Record-level sharing: org-wide defaults, ownership, the role hierarchy and
// manual shares. Only users entered through System.runAs are restricted.
public static partial class SharingRuntime
{
    private enum Mode { Inherit, With, Without }
    private enum Kind { Open, Owned, Activity, Child, Share }

    private sealed class Model
    {
        public string Name;
        public Kind Kind;
        public string Text;
        public ShareLevel Default;
        public string Parent;
        public bool WriteNeedsRead;
        public string Share, ShareParent, ShareAccess;
    }

    private static readonly Dictionary<string, string> Declared = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Model> Models = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<ClrType, Mode> Modes = new();
    private static readonly ConcurrentDictionary<MethodBase, bool> TestMethods = new();
    private static readonly Regex UserMode = new(@"(?:\s+|(?<=[\'\)]))WITH\s+USER_MODE\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Defaults of a new developer org.
    private static readonly Dictionary<string, string> Standard = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Account"] = "ReadWrite", ["Contact"] = "ReadWrite", ["Opportunity"] = "ReadWrite", ["Lead"] = "ReadWriteTransfer",
        ["Case"] = "ReadWriteTransfer", ["Campaign"] = "FullAccess", ["Order"] = "ReadWrite", ["Contract"] = "ReadWrite",
        ["Asset"] = "ReadWrite", ["Product2"] = "ReadWrite", ["Pricebook2"] = "ReadSelect", ["WorkOrder"] = "Private",
        ["Task"] = "Private", ["Event"] = "Private", ["Document"] = "ReadWrite",
        ["Quote"] = "ControlledByParent"
    };

    private static readonly Dictionary<string, string> StandardParents = new(StringComparer.OrdinalIgnoreCase)
    {
        ["OpportunityLineItem"] = "OpportunityId", ["OpportunityContactRole"] = "OpportunityId", ["OpportunityTeamMember"] = "OpportunityId",
        ["OpportunityCompetitor"] = "OpportunityId", ["OrderItem"] = "OrderId", ["CaseComment"] = "ParentId", ["CaseContactRole"] = "CasesId",
        ["CaseTeamMember"] = "ParentId", ["CampaignMember"] = "CampaignId", ["CampaignMemberStatus"] = "CampaignId",
        ["AccountContactRelation"] = "AccountId", ["AccountContactRole"] = "AccountId", ["AccountTeamMember"] = "AccountId",
        ["QuoteLineItem"] = "QuoteId", ["QuoteDocument"] = "QuoteId", ["Quote"] = "OpportunityId", ["Entitlement"] = "AccountId",
        ["Contact"] = "AccountId", ["Order"] = "AccountId", ["Contract"] = "AccountId", ["Asset"] = "AccountId",
        ["Note"] = "ParentId", ["Attachment"] = "ParentId"
    };

    public static void Register(string name, string model)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(model)) return;
        Declared[ProjectNamespace.Local(name)] = model.Trim();
        Models.Clear();
    }

    private static Model ModelOf(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (Models.TryGetValue(name, out var known)) return known;
        if (!SchemaCatalog.Contains(name)) return null;
        return Models[name] = Build(SecurityRuntime.Canonical(name));
    }

    internal static string ModelName(string name)
    {
        var model = ModelOf(name);
        if (model == null) return null;
        if (model.Name is "Note" or "Attachment") return "ReadWrite";
        return model.Text ?? (model.Name == "User" ? "Read" : ReportedModel(model.Name));
    }

    private static Model Build(string name)
    {
        var model = new Model { Name = name, Kind = Kind.Open };
        var custom = name.EndsWith("__c", StringComparison.OrdinalIgnoreCase);
        if (name.EndsWith("Share", StringComparison.OrdinalIgnoreCase))
        {
            var isCustom = name.EndsWith("__Share", StringComparison.OrdinalIgnoreCase);
            var owner = isCustom ? name[..^7] + "__c" : name[..^5];
            if ((isCustom || Standard.ContainsKey(owner)) && SchemaCatalog.Contains(owner))
            {
                model.Kind = Kind.Share;
                var generic = isCustom || GenericShare(SecurityRuntime.Canonical(owner));
                model.Parent = generic ? "ParentId" : owner + "Id";
                model.ShareAccess = generic ? "AccessLevel" : owner + "AccessLevel";
                model.Share = owner;
                return model;
            }
        }

        if (custom && !string.IsNullOrEmpty(SchemaCatalog.GetCustomSettingsType(name))) return model;
        var text = Declared.GetValueOrDefault(name);
        if (text == null && name is "Task" or "Event") text = Declared.GetValueOrDefault("Activity");
        text ??= Standard.GetValueOrDefault(name);

        string master = null;
        var writeNeedsRead = false;
        if (custom)
        {
            var field = SchemaCatalog.GetType(name).getDescribe().fields.getMap().Values.Select(t => t.getDescribe())
                .Where(f => f.isMasterDetail()).OrderBy(f => f.getRelationshipOrder() ?? 0).FirstOrDefault();
            master = field?.getName();
            writeNeedsRead = field?.isWriteRequiresMasterRead() == true;
            text ??= master != null ? "ControlledByParent" : "ReadWrite";
        }
        else
        {
            master = StandardParents.GetValueOrDefault(name);
            if (text == null && master != null) text = "ControlledByParent";
        }

        if (text == null) return model;
        model.Text = text;
        switch (text.ToLowerInvariant())
        {
            case "controlledbyparent" or "controlledbycampaign" or "controlledbylead":
                if (master == null) { model.Kind = Kind.Owned; model.Default = ShareLevel.Edit; break; }
                model.Kind = Kind.Child;
                model.Parent = master;
                model.WriteNeedsRead = writeNeedsRead;
                return model;
            case "private": model.Default = ShareLevel.None; break;
            case "read" or "readselect": model.Default = ShareLevel.Read; break;
            case "readwritetransfer": model.Default = ShareLevel.Transfer; break;
            case "fullaccess": model.Default = ShareLevel.All; break;
            default: model.Default = ShareLevel.Edit; break;
        }

        if (name is "Task" or "Event")
        {
            model.Kind = Kind.Activity;
            return model;
        }

        if (SecurityRuntime.FieldOf(name, "OwnerId") == null) return model;
        model.Kind = Kind.Owned;
        var share = custom ? name[..^3] + "__Share" : name + "Share";
        if (SchemaCatalog.Contains(share))
        {
            model.Share = share;
            var generic = custom || GenericShare(name);
            model.ShareParent = generic ? "ParentId" : name + "Id";
            model.ShareAccess = generic ? "AccessLevel" : name + "AccessLevel";
        }

        return model;
    }

    // ---------- Evaluation ----------

    internal sealed partial class Viewer
    {
        public readonly ID User;
        public readonly SecurityRuntime.Grant Grant;
        public bool UserMode;
        private ID role;
        private HashSet<ID> groups;
        private readonly Dictionary<string, Dictionary<ID, ShareLevel>> shares = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<ID, bool> below = new();

        public Viewer(ID user, SecurityRuntime.Grant grant) { User = user; Grant = grant; }

        public ShareLevel Of(SObject record) => record == null ? ShareLevel.All : Of(record, ModelOf(record.ApiName), 0);

        private ShareLevel Of(SObject record, Model model, int depth)
        {
            if (model == null || depth > 6) return ShareLevel.All;
            switch (model.Kind)
            {
                case Kind.Open: return ShareLevel.All;
                case Kind.Share:
                {
                    var parent = SecurityRuntime.Stored(Id(record, model.Parent));
                    return parent == null ? ShareLevel.All : Of(parent, ModelOf(parent.ApiName), depth + 1);
                }
                case Kind.Child:
                {
                    var crud = SecurityRuntime.ObjectAccess(Grant, model.Name);
                    if (crud.HasFlag(Crud.ModifyAll)) return ShareLevel.All;
                    var parent = SecurityRuntime.Stored(Id(record, model.Parent));
                    // A contact without an account is private to its owner.
                    if (parent == null) return SecurityRuntime.FieldOf(model.Name, "OwnerId") == null || (model.Name == "Contact" ? Id(record, "OwnerId") is not { } holder || holder == User : Owns(record)) ? ShareLevel.All : Grant.ViewAllData || crud.HasFlag(Crud.ViewAll) ? ShareLevel.Read : ShareLevel.None;
                    var level = Of(parent, ModelOf(parent.ApiName), depth + 1);
                    if (level >= ShareLevel.Edit || (model.WriteNeedsRead && level >= ShareLevel.Read)) return ShareLevel.Delete;
                    return Grant.ViewAllData || crud.HasFlag(Crud.ViewAll) ? ShareLevel.Read : level;
                }
            }

            var access = SecurityRuntime.ObjectAccess(Grant, model.Name);
            if (access.HasFlag(Crud.ModifyAll) || model.Default == ShareLevel.All) return ShareLevel.All;
            var owner = Id(record, "OwnerId");
            if (owner == null || owner == User || Inherits(record, model, owner)) return ShareLevel.All;
            if (owner.to15().StartsWith("00G", StringComparison.Ordinal) && InGroup(owner)) return ShareLevel.All;

            var result = model.Name == "Contact" && Id(record, "AccountId") == null ? ShareLevel.None : model.Default;
            if (result < ShareLevel.Read && (Grant.ViewAllData || access.HasFlag(Crud.ViewAll))) result = ShareLevel.Read;
            if (model.Kind == Kind.Activity)
            {
                if (result >= ShareLevel.Read || record.Peek("IsPrivate") is true) return result;
                var related = SecurityRuntime.Stored(Id(record, "WhatId")) ?? SecurityRuntime.Stored(Id(record, "WhoId"));
                if (related == null) return result;
                var relatedModel = ModelOf(related.ApiName);
                if (UserMode && !SecurityRuntime.Can(Grant, related.ApiName, AccessOp.Read)) return result;
                return Of(related, relatedModel, depth + 1) >= ShareLevel.Read ? ShareLevel.Read : result;
            }

            if (model.Share != null && record.Id != null && Shares(model).TryGetValue(record.Id, out var shared) && shared > result) result = shared;
            return result;
        }

        private bool Owns(SObject record) => Id(record, "OwnerId") is not { } owner || owner == User || Below(owner);

        private Dictionary<ID, ShareLevel> Shares(Model model)
        {
            if (shares.TryGetValue(model.Name, out var map)) return map;
            shares[model.Name] = map = new Dictionary<ID, ShareLevel>();
            foreach (var row in CorpusApiRuntime.All(model.Share))
            {
                if (SecurityRuntime.Same(Convert.ToString(row.Peek("RowCause")), "Owner")) continue;
                if (Rules.Count > 0 && IsRuleRow(row)) continue;
                var target = Id(row, "UserOrGroupId");
                var parent = Id(row, model.ShareParent);
                if (target == null || parent == null) continue;
                if (target != User && !(target.to15().StartsWith("00G", StringComparison.Ordinal) ? InGroup(target) : Below(target))) continue;
                var level = Convert.ToString(row.Peek(model.ShareAccess))?.ToLowerInvariant() switch
                {
                    "read" => ShareLevel.Read, "edit" => ShareLevel.Edit, "all" => ShareLevel.All, _ => ShareLevel.None
                };
                if (!map.TryGetValue(parent, out var old) || level > old) map[parent] = level;
            }

            AddRuleShares(model, map);
            return map;
        }

        private ID Role => role ??= User == SecurityRuntime.DefaultUserId ? SecurityRuntime.DefaultRoleId : Id(SecurityRuntime.Stored(User), "UserRoleId");

        // Records owned by users lower in the role hierarchy are shared upward.
        private bool Below(ID owner)
        {
            if (Role == null) return false;
            if (below.TryGetValue(owner, out var known)) return known;
            var found = false;
            var at = Id(SecurityRuntime.Stored(Id(SecurityRuntime.Stored(owner), "UserRoleId")), "ParentRoleId");
            for (var i = 0; at != null && i < 50; i++)
            {
                if (at == Role) { found = true; break; }
                at = Id(SecurityRuntime.Stored(at), "ParentRoleId");
            }

            return below[owner] = found;
        }

        private HashSet<ID> Groups()
        {
            if (groups != null) return groups;
            groups = new HashSet<ID>();
            var members = CorpusApiRuntime.All("GroupMember").Select(m => (Group: Id(m, "GroupId"), Member: Id(m, "UserOrGroupId"))).ToArray();
            foreach (var group in CorpusApiRuntime.All("Group"))
            {
                var type = Convert.ToString(group.Peek("Type"));
                if (type is "Organization" or "PRMOrganization" or "AllCustomerPortal") { if (BuiltInMember(type, User)) groups.Add(group.Id); }
                else if (Role != null && Id(group, "RelatedId") is { } related)
                {
                    if (related == Role && type != null && type.StartsWith("Role", StringComparison.OrdinalIgnoreCase)) groups.Add(group.Id);
                    else if (type != null && type.StartsWith("RoleAndSubordinates", StringComparison.OrdinalIgnoreCase))
                    {
                        var at = Role;
                        for (var i = 0; at != null && i < 50; i++)
                        {
                            if (at == related) { groups.Add(group.Id); break; }
                            at = Id(SecurityRuntime.Stored(at), "ParentRoleId");
                        }
                    }
                }
            }

            bool grew;
            do
            {
                grew = false;
                foreach (var (group, member) in members)
                    if (group != null && member != null && (member == User || groups.Contains(member)) && groups.Add(group)) grew = true;
            } while (grew);
            return groups;
        }
    }

    private static ID Id(SObject record, string field)
    {
        if (record == null) return null;
        try { return DataCompatRuntime.AsId(record.Peek(field)); }
        catch (global::System.Exception) { return null; }
    }

    // ---------- Sharing mode of the calling code ----------

    private static Mode ModeOf(ClrType type) => Modes.GetOrAdd(type, t =>
        t.IsDefined(typeof(WithSharingAttribute), false) ? Mode.With
        : t.IsDefined(typeof(WithoutSharingAttribute), false) ? Mode.Without : Mode.Inherit);

    private static bool IsTestMethod(MethodBase method) => TestMethods.GetOrAdd(method, m =>
        m.GetCustomAttributesData().Any(a => a.AttributeType.Name is "TestAttribute" or "TestCaseAttribute" or "IsTestAttribute" or "TestSetupAttribute"));

    private static bool Enforced()
    {
        var entered = false;
        for (var skip = 2; ; skip++)
        {
            var method = new StackFrame(skip, false).GetMethod();
            if (method == null) return entered;
            var type = method.DeclaringType;
            if (type == null) continue;
            if (!ExceptionOrigin.IsUser(type.Assembly))
            {
                // Triggers and flows run without sharing unless a class they call says otherwise.
                if (type == typeof(TriggerDispatcher) && method.Name == "FireGroup" || type == typeof(FlowExecution)) return false;
                continue;
            }

            while (type.DeclaringType != null && (type.Name.Contains('<') || type.IsDefined(typeof(global::System.Runtime.CompilerServices.CompilerGeneratedAttribute), false)))
                type = type.DeclaringType;
            if (type.Namespace is "Apex.System" or "Apex.SObjects" || type.Namespace == null) continue;
            entered = true;
            // The platform ignores the sharing keyword of a test class in its test methods.
            if (IsTestMethod(method)) return true;
            switch (ModeOf(type))
            {
                case Mode.With: return true;
                case Mode.Without: return false;
            }
        }
    }

    private static bool userMode;

    // Carries USER_MODE past the point where the clause is stripped.
    internal static IDisposable Enter(string soql, AccessLevel level)
    {
        if (!SecurityRuntime.HasRunAsUser || userMode) return null;
        if (level != AccessLevel.USER_MODE && (soql == null || soql.IndexOf("USER_MODE", StringComparison.OrdinalIgnoreCase) < 0 || !UserMode.IsMatch(DataCompatRuntime.Mask(soql)))) return null;
        userMode = true;
        return new Scope(() => userMode = false);
    }

    private sealed class Scope : IDisposable
    {
        private readonly Action exit;
        public Scope(Action exit) => this.exit = exit;
        public void Dispose() => exit();
    }

    private static Viewer Current(bool user)
    {
        if (!SecurityRuntime.HasRunAsUser) return null;
        user |= userMode;
        if (!user && !Enforced()) return null;
        var grant = SecurityRuntime.Current();
        return grant == null ? null : new Viewer(SecurityRuntime.UserId, grant) { UserMode = user };
    }

    // ---------- Queries ----------

    private static Viewer active;

    internal static R Query<R>(Func<string, Map<string, object>, R> handler, string soql, Map<string, object> binds, AccessLevel level)
    {
        if (!SecurityRuntime.HasRunAsUser) return handler(soql, binds);
        var viewer = Current(level == AccessLevel.USER_MODE);
        if (viewer == null) return handler(soql, binds);
        var previous = active;
        active = viewer;
        try { return handler(soql, binds); }
        finally { active = previous; }
    }

    internal static bool Visible(SObject record, AccessLevel level) =>
        record == null || Current(level == AccessLevel.USER_MODE) is not { } viewer || viewer.Of(record) >= ShareLevel.Read;

    // Called by the query engine for each object it scans.
    public static Map<ID, SObject> Filter(SObjectType type, Map<ID, SObject> rows)
    {
        if (active == null || rows == null || type == null) return rows;
        rows = FilterFiles(type, rows);
        var model = ModelOf(type.ToString());
        if (model == null || model.Kind == Kind.Open || (model.Kind is Kind.Owned or Kind.Activity && model.Default >= ShareLevel.Read && model.Name != "Contact")) return rows;
        var kept = new Map<ID, SObject>();
        foreach (var pair in rows)
            if (pair.Value == null || active.Of(pair.Value) >= ShareLevel.Read) kept.put(pair.Key, pair.Value);
        return kept;
    }

    // ---------- DML ----------

    private static int nested;

    internal static List<T> Dml<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> run) where T : Database.SaveResult, new() =>
        operation == "insert" || records == null ? Shared(records, allOrNone, operation, run) : FileDml(records, allOrNone, operation, (r, a) => Shared(r, a, operation, run));

    private static List<T> Shared<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> run) where T : Database.SaveResult, new()
    {
        if (records == null || records.Count == 0) return run(records, allOrNone);
        if (operation == "insert")
        {
            foreach (var record in records)
                if (record?.ApiName != null && record.ApiName.EndsWith("Share", StringComparison.OrdinalIgnoreCase) && ModelOf(record.ApiName)?.Kind == Kind.Share && record.Peek("RowCause") == null)
                    record.put("RowCause", "Manual");
            return run(records, allOrNone);
        }

        var viewer = nested > 0 ? null : Current(false);
        List<(ID Id, Model Model)> moved = null;
        if (operation is "update" or "upsert")
        {
            foreach (var record in records)
            {
                if (record?.Id == null || ModelOf(record.ApiName) is not { Kind: Kind.Owned, Share: not null } model) continue;
                if (Id(record, "OwnerId") is { } owner && Id(SecurityRuntime.Stored(record.Id), "OwnerId") is { } old && owner != old)
                    (moved ??= new()).Add((record.Id, model));
            }
        }

        List<T> results;
        nested++;
        try
        {
            results = viewer == null ? run(records, allOrNone) : Checked(viewer, records, allOrNone, operation, run);
        }
        finally { nested--; }

        // Manual shares end when ownership changes.
        if (moved != null && LocalDatabase.RemoveHandler != null)
        {
            foreach (var (id, model) in moved)
            {
                if (results != null && !results.Any(r => r.isSuccess() && r.getId() == id)) continue;
                foreach (var row in CorpusApiRuntime.All(model.Share))
                    if (Id(row, model.ShareParent) == id && SecurityRuntime.Same(Convert.ToString(row.Peek("RowCause")), "Manual")) LocalDatabase.RemoveHandler(row.Id);
            }
        }

        return results;
    }

    internal static IDisposable EnterUser() => Enter(null, AccessLevel.USER_MODE);

    internal static void InTrigger(Action body)
    {
        var held = nested;
        var heldMode = userMode;
        nested = 0;
        Parked.Clear();
        userMode = false;
        try { body(); }
        finally { nested = held; userMode = heldMode; }
    }

    private static List<T> Checked<T>(Viewer viewer, List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> run) where T : Database.SaveResult, new()
    {
        Database.Error[] errors = null;
        for (var i = 0; i < records.Count; i++)
        {
            var id = records[i]?.Id;
            if (id == null || SecurityRuntime.Stored(id) is not { } stored || CorpusApiRuntime.IsDeleted(id) != (operation == "undelete")) continue;
            var level = viewer.Of(stored);
            Database.Error error = null;
            if (operation is "delete" or "undelete")
            {
                if (level < ShareLevel.Delete) error = new Database.Error { statusCode = StatusCode.INSUFFICIENT_ACCESS_OR_READONLY, message = "insufficient access rights on object id" };
            }
            else if (level < ShareLevel.Edit)
            {
                error = new Database.Error { statusCode = StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, message = "insufficient access rights on cross-reference id: " + id.to15() };
            }

            if (error == null) continue;
            if (allOrNone) throw TriggerDispatcher.DmlFailure(operation, i, id.ToString(), error);
            (errors ??= new Database.Error[records.Count])[i] = error;
        }

        if (errors == null) return run(records, allOrNone);
        var allowed = new List<SObject>(records.Where((_, i) => errors[i] == null));
        var done = allowed.Count > 0 ? run(allowed, false) : new List<T>();
        var results = new List<T>();
        var next = 0;
        for (var i = 0; i < records.Count; i++)
        {
            if (errors[i] == null) { results.add(done.get(next++)); continue; }
            var failed = new T { success = false, id = records[i].Id.ToString() };
            failed.errors.add(errors[i]);
            results.add(failed);
        }

        return results;
    }

    // ---------- Owner shares ----------

    public static void Prepare(string soql)
    {
        if (Rules.Count > 0 && !recalculating && soql != null && (soql.Contains("Group", StringComparison.OrdinalIgnoreCase) || soql.Contains("UserRole", StringComparison.OrdinalIgnoreCase))) SeedParties();
        if (soql == null || soql.IndexOf("share", StringComparison.OrdinalIgnoreCase) < 0 || LocalDatabase.StoreHandler == null) return;
        foreach (Match m in Regex.Matches(DataCompatRuntime.Mask(soql), @"\bFROM\s+(\w+)", RegexOptions.IgnoreCase))
        {
            var name = m.Groups[1].Value;
            if (SecurityRuntime.Same(name, "Shares"))
            {
                if (ModelOf(DataCompatRuntime.FromObject(soql)) is { Share: not null, Kind: Kind.Owned } outer) SeedOwners(outer);
            }
            else if (name.EndsWith("Share", StringComparison.OrdinalIgnoreCase) && ModelOf(name) is { Kind: Kind.Share } share && ModelOf(share.Share) is { Kind: Kind.Owned } model)
            {
                SeedOwners(model);
            }
        }
    }

    private static void SeedOwners(Model model)
    {
        ParkShares(model);
        Recalculate(model);
        if (model.Default >= ShareLevel.Edit) return;
        var existing = new Dictionary<ID, SObject>();
        foreach (var row in CorpusApiRuntime.All(model.Share))
            if (SecurityRuntime.Same(Convert.ToString(row.Peek("RowCause")), "Owner") && Id(row, model.ShareParent) is { } parent) existing[parent] = row;
        var prefix = SchemaCatalog.GetType(model.Share).getKeyPrefix();
        foreach (var record in CorpusApiRuntime.All(model.Name))
        {
            if (Id(record, "OwnerId") is not { } owner) continue;
            if (existing.TryGetValue(record.Id, out var row))
            {
                row.put("UserOrGroupId", owner);
                continue;
            }

            row = SchemaCatalog.NewSObject(model.Share);
            row.Id = ID.valueOf(prefix + "OWN" + record.Id.to15().Substring(6));
            row.put(model.ShareParent, record.Id);
            row.put("UserOrGroupId", owner);
            row.put(model.ShareAccess, "All");
            row.put("RowCause", "Owner");
            LocalDatabase.StoreHandler(row);
        }
    }

    internal static void Reset()
    {
        userMode = false;
        active = null;
        nested = 0;
    }
}
