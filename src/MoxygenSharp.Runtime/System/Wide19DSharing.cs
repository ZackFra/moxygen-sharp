using System.Text.RegularExpressions;

namespace Apex.System;

// Manual share rules, group cycles and access that flows up the role hierarchy, observed on a live org.
public static partial class SharingRuntime
{
    private const string NoCrossAccess = "insufficient access rights on cross-reference id";

    // Newer standard objects name their share columns the way custom objects do.
    private static bool GenericShare(string owner) =>
        owner == "WorkOrder" && SchemaCatalog.Contains(owner + "Share") && SecurityRuntime.FieldOf(owner + "Share", "ParentId") != null;

    private static string ReportedModel(string name) => name switch { "ServiceContract" => "Private", "Solution" => "ReadWrite", _ => null };

    private static bool IsGroupId(ID id) => id != null && id.to15().StartsWith("00G", StringComparison.Ordinal);

    internal sealed partial class Viewer
    {
        private Dictionary<ID, bool> above;

        // Private events and contacts without an account stay with their owner.
        private bool Inherits(SObject record, Model model, ID owner)
        {
            if (!Below(owner)) return false;
            if (model.Kind == Kind.Activity) return GeneratedFieldAccess.Flag(record.GetStoredField("IsPrivate")) != true;
            return model.Name != "Contact" || Id(record, "AccountId") != null;
        }

        private bool InGroup(ID group) => Groups().Contains(group) || Role != null && AboveGroup(group, above ??= new Dictionary<ID, bool>(), true);

        // Only the group that receives the share decides whether managers inherit it.
        private bool AboveGroup(ID group, Dictionary<ID, bool> cache, bool top)
        {
            if (cache.TryGetValue(group, out var known)) return known;
            cache[group] = false;
            var target = SecurityRuntime.Stored(group);
            if (target == null || top && GeneratedFieldAccess.Flag(target.GetStoredField("DoesIncludeBosses")) == false) return false;
            if (Id(target, "RelatedId") is { } related) return cache[group] = RoleBelow(related);
            foreach (var m in CorpusApiRuntime.All("GroupMember"))
            {
                if (Id(m, "GroupId") != group || Id(m, "UserOrGroupId") is not { } member) continue;
                if (IsGroupId(member) ? AboveGroup(member, cache, false) : Below(member)) return cache[group] = true;
            }
            return false;
        }

        internal bool OwnsRecord(SObject record)
        {
            var owner = Id(record, "OwnerId");
            return owner == null || owner == User || Below(owner) || IsGroupId(owner) && InGroup(owner);
        }
    }

    internal static bool IsOwnedBy(ID user, SObject record) =>
        ModelOf(record?.ApiName) is { Kind: Kind.Owned } && new Viewer(user, null).OwnsRecord(record);

    // ---------- Share DML ----------

    private static Model StrictShare(SObject r)
    {
        if (r?.ApiName == null || !r.ApiName.EndsWith("Share", StringComparison.OrdinalIgnoreCase)) return null;
        if (ModelOf(r.ApiName) is not { Kind: Kind.Share } share || ModelOf(share.Share) is not { Kind: Kind.Owned, Share: not null } model) return null;
        return model.Default < ShareLevel.Edit ? model : null;
    }

    private static List<T> Wide19DDml<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> run) where T : Database.SaveResult, new()
    {
        if (records == null || records.Count == 0 || nested > 0 || operation is not ("insert" or "update" or "delete") || records[0]?.ApiName is not { } name) return Dml(records, allOrNone, operation, run);
        var members = name == "GroupMember" && operation == "insert";
        var model = members ? null : StrictShare(records[0]);
        if (!members && model == null || StandardRecordDefaults.LenientWrites) return Dml(records, allOrNone, operation, run);

        var preset = new T[records.Count];
        var any = false;
        Viewer viewer = null;
        if (model != null && SecurityRuntime.HasRunAsUser && SecurityRuntime.Current() is { AdminKnown: true } grant) viewer = new Viewer(SecurityRuntime.UserId, grant);
        Dictionary<string, SObject> existing = null;
        global::System.Collections.Generic.List<(ID Group, ID Member)> pending = null;
        for (var i = 0; i < records.Count; i++)
        {
            var r = records[i];
            if (r?.ApiName != name) continue;
            Database.Error error;
            if (members)
            {
                error = CheckCycle(r, pending ??= MemberEdges());
            }
            else if (operation == "insert")
            {
                error = r.Id != null ? null : CheckShareInsert(model, r, viewer);
                if (error == null && r.Id == null)
                {
                    existing ??= CorpusApiRuntime.All(model.Share).Where(s => ShareKey(model, s) != null).GroupBy(s => ShareKey(model, s)).ToDictionary(g => g.Key, g => g.First());
                    // Sharing again with the same grantee updates the earlier row.
                    if (ShareKey(model, r) is { } key && existing.TryGetValue(key, out var old))
                    {
                        old.put(model.ShareAccess, r.GetStoredField(model.ShareAccess));
                        LocalDatabase.StoreHandler(old);
                        r.Id = old.Id;
                        preset[i] = new T { success = true, id = old.Id.ToString() };
                        any = true;
                        continue;
                    }
                }
            }
            else error = CheckShareChange(model, r, operation, viewer);
            if (error == null) continue;
            if (allOrNone) throw TriggerDispatcher.DmlFailure(operation, i, r.Id?.ToString(), error);
            preset[i] = new T { success = false };
            preset[i].errors.add(error);
            any = true;
        }
        return any ? Wide11BCompat.Splice(records, preset, kept => Dml(kept, allOrNone, operation, run)) : Dml(records, allOrNone, operation, run);
    }

    private static string ShareKey(Model model, SObject r) =>
        Id(r, model.ShareParent) is { } parent && Id(r, "UserOrGroupId") is { } who
            ? parent.to15() + who.to15() + (Str(r, "RowCause") ?? "Manual").ToLowerInvariant() : null;

    private static bool Reserved(string cause) => cause != null && cause.ToLowerInvariant() is "owner" or "rule" or "implicitchild" or "implicitparent";

    private static Database.Error ReservedCause() => Wide17DError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "field integrity exception: RowCause (Specified value is reserved and cannot be used)", "RowCause");

    private static Database.Error CheckLevel(Model model, string level)
    {
        switch (level?.ToLowerInvariant())
        {
            case "read" or "edit": return null;
            case "all": return Wide17DError(StatusCode.INVALID_ACCESS_LEVEL, "");
            case null: return null;
        }
        var label = model.ShareAccess == "AccessLevel" ? "Custom Object Access" : SecurityRuntime.FieldOf(model.Share, model.ShareAccess)?.getLabel() ?? model.ShareAccess;
        return Wide17DError(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, $"{label}: bad value for restricted picklist field: {level}", model.ShareAccess);
    }

    private static Database.Error CheckShareInsert(Model model, SObject r, Viewer viewer)
    {
        var parentId = Id(r, model.ShareParent);
        if (parentId == null) return Wide17DError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "invalid parent id", model.ShareParent);
        var who = Id(r, "UserOrGroupId");
        if (who == null) return Wide17DError(StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [UserOrGroupId]", "UserOrGroupId");
        var level = Str(r, model.ShareAccess);
        if (string.IsNullOrEmpty(level)) return Wide17DError(StatusCode.REQUIRED_FIELD_MISSING, $"Required fields are missing: [{model.ShareAccess}]", model.ShareAccess);
        if (CheckLevel(model, level) is { } bad) return bad;
        var cause = Str(r, "RowCause");
        if (Reserved(cause)) return ReservedCause();
        if (cause != null && model.Name is "WorkOrder" && !SecurityRuntime.Same(cause, "Manual"))
            return Wide17DError(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, $"Row Cause: bad value for restricted picklist field: {cause}", "RowCause");
        var isUser = who.to15().StartsWith("005", StringComparison.Ordinal);
        if (!isUser && !IsGroupId(who)) return Wide17DError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "User/Group ID: id value of incorrect type: " + who, "UserOrGroupId");
        var parent = SecurityRuntime.Stored(parentId);
        if (parent == null || CorpusApiRuntime.IsDeleted(parentId))
            return model.Name == "WorkOrder" ? Wide17DError(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id") : null;
        var grantee = SecurityRuntime.Stored(who);
        if (isUser && GeneratedFieldAccess.Flag(grantee?.GetStoredField("IsActive")) == false)
            return Wide17DError(StatusCode.INACTIVE_OWNER_OR_USER, $"operation performed with inactive user [{who.to15()}]");
        if (!isUser && SecurityRuntime.Same(Str(grantee, "Type"), "Queue"))
            return Wide17DError(StatusCode.FIELD_INTEGRITY_EXCEPTION, $"field integrity exception: unknown (invalid user or group: {who.to15()})", "unknown");
        if (viewer != null && viewer.Of(parent) < ShareLevel.All) return Wide17DError(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, NoCrossAccess);
        if ((cause == null || SecurityRuntime.Same(cause, "Manual")) && Id(parent, "OwnerId") == who)
            return Wide17DError(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, NoCrossAccess);
        return null;
    }

    private static Database.Error CheckShareChange(Model model, SObject r, string operation, Viewer viewer)
    {
        if (r.Id == null || CorpusApiRuntime.IsDeleted(r.Id) || SecurityRuntime.Stored(r.Id) is not { } stored) return null;
        var reserved = Reserved(Str(stored, "RowCause"));
        if (operation == "delete")
            return reserved ? Wide17DError(StatusCode.DELETE_FAILED, "cannot delete owner, rule or ar implicit share rows, id=" + r.Id.to15()) : null;
        if (reserved) return ReservedCause();
        if (CheckLevel(model, Str(r, model.ShareAccess)) is { } bad) return bad;
        if (viewer != null && SecurityRuntime.Stored(Id(stored, model.ShareParent)) is { } parent && viewer.Of(parent) < ShareLevel.All)
            return Wide17DError(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, NoCrossAccess);
        return null;
    }

    // ---------- Group cycles ----------

    private static global::System.Collections.Generic.List<(ID Group, ID Member)> MemberEdges() =>
        CorpusApiRuntime.All("GroupMember").Select(m => (Id(m, "GroupId"), Id(m, "UserOrGroupId"))).Where(e => e.Item1 != null && IsGroupId(e.Item2)).ToList();

    private static Database.Error CheckCycle(SObject r, global::System.Collections.Generic.List<(ID Group, ID Member)> edges)
    {
        var group = Id(r, "GroupId");
        var member = Id(r, "UserOrGroupId");
        if (group == null || !IsGroupId(member) || group == member) return null;
        var seen = new HashSet<ID>();
        var stack = new Stack<ID>();
        stack.Push(member);
        while (stack.Count > 0)
        {
            var at = stack.Pop();
            if (!seen.Add(at)) continue;
            foreach (var e in edges)
            {
                if (e.Group != at) continue;
                if (e.Member == group) return Wide17DError(StatusCode.CIRCULAR_DEPENDENCY, "One of the groups below is already a parent of this group.", "UserOrGroupId");
                stack.Push(e.Member);
            }
        }
        edges.Add((group, member));
        return null;
    }

    // ---------- Shares follow their parent ----------

    private static readonly Dictionary<string, global::System.Collections.Generic.List<SObject>> Parked = new(StringComparer.OrdinalIgnoreCase);

    private static void ParkShares(Model model)
    {
        if (LocalDatabase.RemoveHandler == null || model.Share == null) return;
        if (!Parked.TryGetValue(model.Share, out var parked)) Parked[model.Share] = parked = new();
        for (var i = parked.Count - 1; i >= 0; i--)
        {
            var parent = Id(parked[i], model.ShareParent);
            if (CorpusApiRuntime.IsDeleted(parent)) continue;
            if (SecurityRuntime.Stored(parent) != null && SecurityRuntime.Stored(parked[i].Id) == null) LocalDatabase.StoreHandler(parked[i]);
            parked.RemoveAt(i);
        }
        foreach (var row in CorpusApiRuntime.All(model.Share))
        {
            if (Id(row, model.ShareParent) is not { } parent || !CorpusApiRuntime.IsDeleted(parent)) continue;
            if (!SecurityRuntime.Same(Str(row, "RowCause"), "Owner")) parked.Add(row);
            LocalDatabase.RemoveHandler(row.Id);
        }
    }

    // ---------- Role groups ----------

    private static readonly Regex SubordinateFilter = new(@"(?<![\w.])Type\s*(?:=\s*'RoleAndSubordinates'|IN\s*\(([^)]*'RoleAndSubordinates'[^)]*)\))", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static void FillSubordinateGroups(string query)
    {
        if (query == null || LocalDatabase.StoreHandler == null || query.IndexOf("Group", StringComparison.OrdinalIgnoreCase) < 0) return;
        if (query.IndexOf("RelatedId", StringComparison.OrdinalIgnoreCase) < 0 && query.IndexOf("RoleAndSubordinates", StringComparison.OrdinalIgnoreCase) < 0) return;
        var roles = CorpusApiRuntime.All("UserRole").ToArray();
        if (roles.Length == 0) return;
        var have = CorpusApiRuntime.All("Group").Where(g => Str(g, "Type")?.StartsWith("RoleAndSubordinates", StringComparison.OrdinalIgnoreCase) == true).Select(g => Id(g, "RelatedId")).ToHashSet();
        var n = 1;
        foreach (var role in roles)
        {
            if (have.Contains(role.Id)) continue;
            while (SecurityRuntime.Stored(ID.valueOf("00GSYS" + n.ToString("000000000"))) != null) n++;
            Seed("Group", "00GSYS" + n.ToString("000000000"), ("Type", "RoleAndSubordinatesInternal"), ("DeveloperName", Str(role, "DeveloperName")), ("RelatedId", role.Id), ("DoesIncludeBosses", true));
        }
    }

    // Without digital experiences, a filter on RoleAndSubordinates matches the internal variant.
    internal static string SubordinateQuery(string soql)
    {
        if (soql == null || soql.IndexOf("'RoleAndSubordinates'", StringComparison.OrdinalIgnoreCase) < 0 || !SecurityRuntime.Same(DataCompatRuntime.FromObject(soql), "Group")) return soql;
        FillSubordinateGroups(soql);
        if (CorpusApiRuntime.All("Group").Any(g => SecurityRuntime.Same(Str(g, "Type"), "RoleAndSubordinates"))) return soql;
        return SubordinateFilter.Replace(soql, m => m.Groups[1].Success
            ? "Type IN (" + m.Groups[1].Value + ",'RoleAndSubordinatesInternal')"
            : "Type IN ('RoleAndSubordinates','RoleAndSubordinatesInternal')");
    }
}

public static partial class CorpusApiRuntime
{
    private const string AccessRule = "Can filter on only UserId = [single ID], either RecordId = [single ID] or RecordId IN [list of IDs], and Has*Access = true";

    private static void CheckAccessLimits(string soql, string where, Map<string, object> binds)
    {
        var filter = DataCompatRuntime.Mask(where);
        if (Regex.IsMatch(filter, @"(?<![\w.:])UserId\s+IN\b", RegexOptions.IgnoreCase)) throw new QueryException(AccessRule);
        if (Regex.IsMatch(filter, @"(?<![\w.:])Has\w+Access\s*=\s*true\b", RegexOptions.IgnoreCase)
            && Regex.Match(soql, @"^\s*SELECT\s+(.*?)\s+FROM\b", RegexOptions.IgnoreCase | RegexOptions.Singleline) is { Success: true } head && head.Groups[1].Value.Contains(','))
            throw new QueryException("Cannot filter on a Has*Access field when selecting a result field in addition to RecordId");
        if (AccessTargets(soql, binds).Count > 200) throw new QueryException("Number of records exceeds limit: 200");
    }

    // Returns true when the row was handled here.
    private static bool Wide19DAccess(ID user, ID id, SObject record, SecurityRuntime.Grant grant)
    {
        if (SecurityRuntime.HidesAccess(user, record))
        {
            var key = user.to15() + id.to15();
            if (Access.Remove(key, out var old)) LocalDatabase.RemoveHandler?.Invoke(old);
            return true;
        }
        var name = record.ApiName;
        if (name == "User")
        {
            var g = grant ?? SecurityRuntime.EffectiveFor(user);
            if (g == null) PutAccess(user, id, "All", "re--a");
            else if (id == user) PutAccess(user, id, "Edit", "re---");
            else if (!g.AdminKnown) return false;
            else PutAccess(user, id, SecurityRuntime.ManagesUsers(g) ? "Edit" : "Read", SecurityRuntime.ManagesUsers(g) ? "re---" : "r----");
            return true;
        }
        if (grant is not { AdminKnown: true }) return false;
        var crud = SecurityRuntime.ObjectAccess(grant, name);
        if (!crud.HasFlag(Crud.Read) || crud.HasFlag(Crud.Edit)) return false;
        switch (name)
        {
            case "Group": PutAccess(user, id, "All", "r--ta"); return true;
            case "UserRole": PutAccess(user, id, "All", "redta"); return true;
            case "Profile": PutAccess(user, id, "All", "re-ta"); return true;
        }
        if (crud == Crud.Read && SecurityRuntime.IsGovernedObject(name) && SharingRuntime.IsOwnedBy(user, record)) { PutAccess(user, id, "All", "r---a"); return true; }
        return false;
    }

    private static void PutAccess(ID user, ID id, string level, string flags)
    {
        var values = new (string, object)[] { ("UserId", user), ("RecordId", id.ToString()), ("HasReadAccess", flags[0] != '-'), ("HasEditAccess", flags[1] != '-'),
            ("HasDeleteAccess", flags[2] != '-'), ("HasTransferAccess", flags[3] != '-'), ("HasAllAccess", flags[4] != '-'), ("MaxAccessLevel", level) };
        var key = user.to15() + id.to15();
        if (Access.TryGetValue(key, out var row) && Stored(row) is { } existing)
            foreach (var (field, value) in values) existing.put(field, value);
        else Access[key] = Store("UserRecordAccess", values).Id;
    }
}
