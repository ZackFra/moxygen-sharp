using System.Xml.Linq;
using Rx = global::System.Text.RegularExpressions.Regex;
using RxO = global::System.Text.RegularExpressions.RegexOptions;
using ClrType = global::System.Type;
using AccessLevel = Apex.System.System.AccessLevel;
using Dml = Apex.System.SecurityEnforcement.Dml;

namespace Apex.System;

public static class Wide10ACompat
{
    // A failed cast names the type the collection was created with.
    internal static object Original(object value) => value is IApexView { Group: { Strict: true } g } ? g.Root : value;

    internal const string UnsupportedSuffix = " If you are attempting to use a custom object, be sure to append the '__c' after the entity name. Please reference your WSDL or the describe call for the appropriate names.";

    // Collections whose runtime type is the one user Apex declared.
    public static List<T> Declared<T>(List<T> list) { list.Declared = true; return list; }
    public static Map<K, V> Declared<K, V>(Map<K, V> map) { map.Declared = true; return map; }

    internal static object Mark(object value)
    {
        if (value is IDeclaredCollection c) c.Declared = true;
        return value;
    }

    internal static object MarkTree(object value)
    {
        if (value is List<object> list) { list.Declared = true; foreach (var item in list) MarkTree(item); }
        else if (value is Map<string, object> map) { map.Declared = true; foreach (var item in map.Values) MarkTree(item); }
        return value;
    }

    public static T Source<T>(T source) where T : class => source ?? throw new NullPointerException(ApexExceptions.NullMessage);
    public static T Items<T>(T items) where T : class => items ?? throw new NullPointerException(ApexExceptions.NullMessage);
    public static T Argument<T>(T items) where T : class => items ?? throw new NullPointerException("Argument 1 cannot be null");

    public static ApexBoolean CastBoolean(object value)
    {
        var raw = ApexBoxing.Unbox(value);
        if (raw is null or bool) return ApexBoxing.ToBoolean(value);
        throw new TypeException($"Invalid conversion from runtime type {ApexCovariance.RuntimeName(raw)} to Boolean");
    }

    public static ApexInteger CastInteger(object value) =>
        ApexBoxing.Unbox(value) is bool ? throw new TypeException("Invalid conversion from runtime type Boolean to Integer") : ApexBoxing.ToInteger(value);

    // === between boxed values: numbers and booleans never match, dates and Ids match only themselves.
    internal static bool Boxed(object value) => value is int or long or double or decimal or float or short or byte or bool;

    internal static bool ByReference(object left, object right) =>
        Boxed(left) || Boxed(right) || left is Date or Datetime or Time || right is Date or Datetime or Time || left is ID && right is ID;

    internal static bool IsMuting(ID id) => id != null && id.to15().StartsWith("0QM", StringComparison.Ordinal);
}

internal interface IDeclaredCollection { bool Declared { get; set; } }

public partial class List<T> : IDeclaredCollection
{
    internal bool Declared;
    bool IDeclaredCollection.Declared { get => Declared; set => Declared = value; }
}

public partial class Map<TKey, TValue> : IDeclaredCollection
{
    internal bool Declared;
    bool IDeclaredCollection.Declared { get => Declared; set => Declared = value; }

    public SObjectType getSObjectType()
    {
        var root = (IApexView)this;
        root = ApexCovariance.RootOf(root);
        var type = root.ElementType;
        if (type != typeof(SObject) && typeof(SObject).IsAssignableFrom(type)) return SchemaCatalog.GetType(type.Name);
        if (type == typeof(SObject))
        {
            if (TypedValues && root.Items().OfType<SObject>().FirstOrDefault() is { } row) return row.getSObjectType();
            throw new TypeException("Operation only applies to concrete SObject value map types: SObject");
        }
        throw new TypeException("Operation only applies to SObject value map types: " + ApexCovariance.Name(root.CollectionType));
    }
}

public static partial class JSON
{
    public static object UserDeserializeUntyped(string json) => Wide10ACompat.MarkTree(ReadUntyped(Wide21CCompat.Json(json)));
}

public static partial class ApexCovariance
{
    // A collection built in Apex keeps its declared type, so narrowing casts fail.
    private static Fit Classify(IApexView root, ClrType target)
    {
        var fit = ClassifyLoose(root, target);
        return fit == Fit.Loose && root is IDeclaredCollection { Declared: true } && Narrows(root.CollectionType, target) ? Fit.None : fit;
    }

    private static bool Narrows(ClrType source, ClrType target)
    {
        if (Definition(source) != Definition(target)) return false;
        var from = source.GetGenericArguments();
        var to = target.GetGenericArguments();
        if (from.Length == 2 && Bare(from[0]) != Bare(to[0])) return true;
        var (element, wanted) = (from[^1], to[^1]);
        if (element == typeof(object)) return wanted != typeof(object);
        if (from.Length == 2 && element == typeof(SObject) && IsRecord(wanted)) return true;
        if (IsNumber(element) && IsNumber(wanted)) return !Widens(element, wanted);
        return IsCollection(element) && IsCollection(wanted) && Narrows(element, wanted);
    }
}

public partial class Database
{
    private static bool AnyUnknown(List<ID> ids, List<SObject> records) =>
        CorpusApiRuntime.IsDeletedHandler != null && records != null && records.Any(r => r == null) && !ids.Any(i => i == null);

    private static DmlException UnknownId(string op, int index, ID id, string code, string message)
    {
        var on = id == null ? $"row {index}" : $"row {index} with id {id}";
        var ex = new DmlException($"{op} failed. First exception on {on}; first error: {code}, {message}: []");
        ex.AddDmlError(index, id?.ToString(), new Error { statusCode = code, message = message });
        return ex;
    }

    // Database.delete and Database.undelete by Id report Ids that match no record.
    private static List<R> ByKnownId<R>(List<ID> ids, bool allOrNone, AccessLevel level, bool deleting, Func<List<SObject>, List<R>> run) where R : SaveResult, new()
    {
        var records = ById(ids);
        if (!AnyUnknown(ids, records)) return run(records);
        var grant = deleting && level == AccessLevel.USER_MODE ? SecurityRuntime.Current() : null;
        Error Missing(ID id)
        {
            if (grant != null && SchemaCatalog.TypeFromId(id)?.ToString() is { } type && !SecurityRuntime.Can(grant, type, AccessOp.Delete))
                return new Error { statusCode = "DELETE_FAILED", message = "insufficient access rights on object id" };
            return deleting
                ? new Error { statusCode = "INVALID_CROSS_REFERENCE_KEY", message = "invalid cross reference id" }
                : new Error { statusCode = "UNDELETE_FAILED", message = "Entity is not in the recycle bin" };
        }

        if (allOrNone)
        {
            var at = records.IndexOf(null);
            var error = Missing(ids[at]);
            Limits.recordDml(records.Count);
            throw UnknownId(deleting ? "Delete" : "Undelete", at, deleting ? null : ids[at], error.statusCode, error.message);
        }

        var known = new List<SObject>(records.Where(r => r != null));
        var done = known.Count == 0 ? new List<R>() : run(known);
        var merged = new List<R>();
        var next = 0;
        for (var i = 0; i < records.Count; i++)
        {
            if (records[i] != null) { merged.add(done[next++]); continue; }
            var failed = new R { success = false, id = ids[i].ToString() };
            failed.errors.add(Missing(ids[i]));
            merged.add(failed);
        }
        return merged;
    }

    private static List<DeleteResult> DeleteIds(List<ID> ids, bool allOrNone, AccessLevel level) =>
        ByKnownId<DeleteResult>(ids, allOrNone, level, true, r => delete(r, allOrNone, level));

    private static List<UndeleteResult> UndeleteIds(List<ID> ids, bool allOrNone, AccessLevel level) =>
        ByKnownId<UndeleteResult>(ids, allOrNone, level, false, r => undelete(r, allOrNone, level));
}

public partial class SObject
{
    // Muting permission sets join a group through PermissionSetGroupComponent.
    private void CheckMutingPut(string name)
    {
        if (ApiName != "MutingPermissionSet" || name == null || (name.StartsWith("Permissions", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("PermissionSet", StringComparison.OrdinalIgnoreCase)) || name.Contains("__") || name.Contains('.')) return;
        if (SoqlCompat.Field(ApiName, name) == null && SoqlCompat.Field(ApiName, name + "Id") == null && !name.Equals("Id", StringComparison.OrdinalIgnoreCase))
            throw new SObjectException($"Invalid field {name} for {ApiName}");
    }
}

public static partial class CorpusApiRuntime
{
    internal static Exception BadGroupId(string text)
    {
        var prefix = SchemaCatalog.GetType("PermissionSetGroup").getKeyPrefix();
        return text is { Length: 15 or 18 } && text.StartsWith(prefix, StringComparison.Ordinal)
            ? new NoDataFoundException("Data Not Available: You do not have Edit access to one of the two records you are trying to merge. Please contact your administrator to get additional access or merge the two records")
            : new StringException("Invalid permission set group id: " + (text ?? "null"));
    }

    internal static void AfterGroupSave(SObject record, ID id)
    {
        if (record.ApiName == "PermissionSetGroup")
        {
            if (Stored(id) is not { } group || group.GetStoredField("Status") != null) return;
            group.put("Status", "Updated");
            GroupPermissionSet(group);
        }
        else if (record.ApiName == "PermissionSetGroupComponent" && Stored(DataCompatRuntime.AsId(record.GetStoredField("PermissionSetGroupId"))) is { } owner)
            owner.put("Status", "Outdated");
    }

    internal static HashSet<ID> MutingSets(ID groupSet) => GroupMembers(groupSet).Where(Wide10ACompat.IsMuting).ToHashSet();

    internal static HashSet<string> MutedEntities(HashSet<ID> muting) => muting.Count == 0 ? new HashSet<string>() :
        All("SetupEntityAccess").Where(r => muting.Contains(DataCompatRuntime.AsId(r.GetStoredField("ParentId"))))
            .Select(r => DataCompatRuntime.AsId(r.GetStoredField("SetupEntityId"))?.to15()).Where(e => e != null).ToHashSet();

    private static readonly Rx AccessFilter = new(@"\bRecordId\s*(?:=|\bIN\b)\s*(:\s*[\w.]+|\([^)]*\)|'[^']*')", RxO.IgnoreCase);

    private static object LongId(object value)
    {
        if (value is not string { Length: 15 } text) return value;
        try { return ID.valueOf(text).ToString(); }
        catch (global::System.Exception) { return value; }
    }

    // UserRecordAccess needs both filters and accepts 15 character Ids.
    private static string AccessQuery(string soql, ref Map<string, object> binds)
    {
        if (soql == null || soql.IndexOf("UserRecordAccess", StringComparison.OrdinalIgnoreCase) < 0 || !SoqlCompat.Same(DataCompatRuntime.FromObject(soql), "UserRecordAccess")) return soql;
        const RxO I = RxO.IgnoreCase;
        var where = Rx.Match(soql, @"\bWHERE\b(.*)", I | RxO.Singleline).Groups[1].Value;
        if (!Rx.IsMatch(where, @"\bUserId\b", I)) throw new QueryException("Where clause must contain UserId = [single ID]");
        if (!Rx.IsMatch(where, @"\bRecordId\b", I)) throw new QueryException("Where clause must contain either RecordId = [single ID] or RecordId IN [list of IDs]");
        Wide11ACompat.CheckAccessQuery(soql, where);
        CheckAccessLimits(soql, where, binds);
        var m = AccessFilter.Match(soql);
        if (!m.Success) return soql;
        var operand = m.Groups[1];
        if (!operand.Value.StartsWith(':'))
            return soql[..operand.Index] + Quoted.Replace(operand.Value, q => "'" + LongId(q.Groups[1].Value) + "'") + soql[(operand.Index + operand.Length)..];
        if (binds == null) return soql;
        var key = operand.Value[1..].Trim();
        var copy = new Map<string, object>();
        foreach (var pair in binds)
        {
            var v = pair.Value;
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                v = v is IEnumerable many and not string ? many.Cast<object>().Select(LongId).ToArray() : LongId(v);
            copy.put(pair.Key, v);
        }
        binds = copy;
        return soql;
    }

    // UserRecordAccess answers for Ids that match no record.
    private static void NoAccess(ID user, ID id)
    {
        var key = user.to15() + id.to15();
        if (Access.TryGetValue(key, out var row) && Stored(row) != null) { RevokeAccess(user, id); return; }
        Access[key] = Store("UserRecordAccess", ("UserId", user), ("RecordId", id.ToString()), ("HasReadAccess", false), ("HasEditAccess", false),
            ("HasDeleteAccess", false), ("HasTransferAccess", false), ("HasAllAccess", false), ("MaxAccessLevel", "None")).Id;
    }
}

internal static partial class StandardRecordDefaults
{
    private static bool PermOn(SObject r, string flag) => r.GetStoredField("Permissions" + flag) is true or "true";

    private static Database.Error Integrity(string message, string field = null) => Err(StatusCode.FIELD_INTEGRITY_EXCEPTION, message, field);

    private static Database.Error Duplicate(string message, string a, string b)
    {
        var e = Err(StatusCode.DUPLICATE_VALUE, message, a);
        e.AddField(b);
        return e;
    }

    // Dependencies and uniqueness of permission rows inserted from Apex.
    internal static Database.Error CheckPermissionRow(SObject r, bool inserting)
    {
        if (!inserting || !SecurityRuntime.IsPermissionObject(r) || r.Id != null) return null;
        var parent = DataCompatRuntime.AsId(r.GetStoredField("ParentId"));
        switch (r.ApiName)
        {
            case "ObjectPermissions":
            {
                bool read = PermOn(r, "Read"), create = PermOn(r, "Create"), edit = PermOn(r, "Edit"), delete = PermOn(r, "Delete"), viewAll = PermOn(r, "ViewAllRecords"), modifyAll = PermOn(r, "ModifyAllRecords");
                if (Wide10ACompat.IsMuting(parent))
                {
                    if (!(read || create || edit || delete || viewAll || modifyAll)) return PermOn(r, "ViewAllFields") ? null : Integrity("You must mute at least one permission: Mute either Create, Modify All Records, or View All Fields.");
                    if (read && !(create && edit && delete && viewAll && modifyAll)) return Integrity("To mute Read, first mute Create, Edit, Delete, View All Records, and Modify All Records.");
                    if (edit && !(delete && modifyAll)) return Integrity("To mute Edit, first mute Delete and Modify All Records.");
                    if (delete && !modifyAll) return Integrity("To mute Delete, first mute Modify All Records.");
                    return null;
                }
                if (parent == null || !parent.to15().StartsWith("0PS", StringComparison.Ordinal)) return null;
                if (!read) return Integrity("You must enable at least one permission.", "Permissions");
                if (modifyAll && !(create && edit && delete && viewAll)) return Integrity("Modify All Records permission requires Read, Write, Create, Delete, and View All Records permissions", "Permissions");
                if (delete && !edit) return Integrity("Delete permission requires Read and Write permissions", "Permissions");
                var target = Convert.ToString(r.GetStoredField("SobjectType"));
                if (CorpusApiRuntime.All("ObjectPermissions").Any(o => Same(o, r, "ParentId") && SecurityRuntime.Same(Convert.ToString(o.GetStoredField("SobjectType")), target)))
                    return Duplicate($"Duplicate ObjectPermissions. Parent: {parent.to15()}, Object: {target}", "ParentId", "SobjectType");
                return null;
            }
            case "FieldPermissions":
                if (parent == null || Wide10ACompat.IsMuting(parent) || PermOn(r, "Read")) return null;
                return Integrity("Read permission is required for: " + r.GetStoredField("Field"));
            case "PermissionSetAssignment":
                return CorpusApiRuntime.All("PermissionSetAssignment").Any(o => SameAssignment(o, r)) ? DuplicateAssignment(r) : null;
            case "PermissionSet":
            {
                if (r.GetStoredField("PermissionSetGroupId") != null || r.GetStoredField("Name") is not string name) return null;
                SecurityRuntime.Seed();
                return CorpusApiRuntime.All("PermissionSet").Any(o => o.GetStoredField("PermissionSetGroupId") == null && SecurityRuntime.Same(Convert.ToString(o.GetStoredField("Name")), name))
                    ? Err("DUPLICATE_DEVELOPER_NAME", "The API name you entered is already in use. Enter a unique API name.", "Name") : null;
            }
        }
        return null;
    }

    private static bool SameAssignment(SObject a, SObject b) => Same(a, b, "AssigneeId") && (Same(a, b, "PermissionSetId") || Same(a, b, "PermissionSetGroupId"));

    private static Database.Error DuplicateAssignment(SObject r) => Duplicate(
        $"Duplicate PermissionSetAssignment. Assignee: {DataCompatRuntime.AsId(r.GetStoredField("AssigneeId"))?.to15()}; Permission Set: {DataCompatRuntime.AsId(r.GetStoredField("PermissionSetId") ?? r.GetStoredField("PermissionSetGroupId"))?.to15()}",
        "AssigneeId", "PermissionSetId");

    internal static Database.Error CheckPermissionBatch(SObject r, List<SObject> batch, int index)
    {
        if (r.ApiName != "PermissionSetAssignment" || r.Id != null) return null;
        for (var i = 0; i < batch.Count; i++)
            if (i != index && batch[i]?.ApiName == r.ApiName && batch[i].Id == null && SameAssignment(batch[i], r)) return DuplicateAssignment(r);
        return null;
    }
}

public static partial class RecipesCompat
{
    private static readonly Dictionary<string, string> MutingFiles = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string[]> GroupMuting = new(StringComparer.OrdinalIgnoreCase);

    public static void RegisterMuting(string name, string xml) => MutingFiles[name] = xml;

    private static void RememberMuting(string group, XElement root) =>
        GroupMuting[group] = root.Elements().Where(e => e.Name.LocalName == "mutingPermissionSets").Select(e => e.Value.Trim()).ToArray();

    // Muting permission sets declared in metadata and the groups that use them.
    private static void SeedMuting()
    {
        if (MutingFiles.Count == 0) return;
        var ids = new Dictionary<string, ID>(StringComparer.OrdinalIgnoreCase);
        var (n, rows, c) = (0, 0, 0);
        Dictionary<string, ID> custom = null;
        foreach (var (name, xml) in MutingFiles.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            var root = XDocument.Parse(xml).Root;
            var set = Put("MutingPermissionSet", "0QM", ++n, ("DeveloperName", name), ("MasterLabel", Text(root, "label") ?? name), ("Language", "en_US"));
            ids[name] = set.Id;
            foreach (var node in root.Elements())
            {
                bool F(string flag) => Text(node, flag) == "true";
                switch (node.Name.LocalName)
                {
                    case "objectPermissions" when Text(node, "object") is { } target:
                        Put("ObjectPermissions", "110", ++rows, ("ParentId", set.Id), ("SobjectType", SecurityRuntime.Canonical(target)),
                            ("PermissionsRead", F("allowRead")), ("PermissionsCreate", F("allowCreate")), ("PermissionsEdit", F("allowEdit")),
                            ("PermissionsDelete", F("allowDelete")), ("PermissionsViewAllRecords", F("viewAllRecords")), ("PermissionsModifyAllRecords", F("modifyAllRecords")));
                        break;
                    case "fieldPermissions" when Text(node, "field") is { } field && field.Contains('.'):
                        Put("FieldPermissions", "01k", ++rows, ("ParentId", set.Id), ("SobjectType", SecurityRuntime.Canonical(field[..field.IndexOf('.')])), ("Field", field),
                            ("PermissionsRead", F("readable")), ("PermissionsEdit", F("editable")));
                        break;
                    case "userPermissions" when F("enabled") && Text(node, "name") is { } flag:
                        set.put("Permissions" + flag, true);
                        break;
                    case "customPermissions" when F("enabled") && Text(node, "name") is { } permission:
                        if (custom == null)
                        {
                            LocalDatabase.QueryHandler?.Invoke("SELECT Id FROM CustomPermission LIMIT 1", new Map<string, object>());
                            custom = new(StringComparer.OrdinalIgnoreCase);
                            foreach (var row in CorpusApiRuntime.All("CustomPermission")) custom[Convert.ToString(row.get("DeveloperName")) ?? ""] = row.Id;
                        }
                        if (custom.TryGetValue(permission, out var entity))
                            Put("SetupEntityAccess", "0J0", ++rows, ("ParentId", set.Id), ("SetupEntityId", entity), ("SetupEntityType", "CustomPermission"));
                        break;
                }
            }
            LocalDatabase.StoreHandler(set);
        }
        foreach (var group in CorpusApiRuntime.All("PermissionSetGroup"))
        {
            if (!GroupMuting.TryGetValue(Convert.ToString(group.GetStoredField("DeveloperName")) ?? "", out var names)) continue;
            foreach (var name in names)
                if (ids.TryGetValue(name, out var id))
                    Put("PermissionSetGroupComponent", Prefix("PermissionSetGroupComponent"), 100000 + ++c, ("PermissionSetGroupId", group.Id), ("PermissionSetId", id));
        }
    }
}

public static partial class SecurityRuntime
{
    // Adds a group's members to the user's sets, or applies them separately when the group mutes permissions.
    private static void ExpandGroup(Grant grant, ID groupSet, HashSet<ID> sets)
    {
        var members = CorpusApiRuntime.GroupMembers(groupSet).ToHashSet();
        var muting = members.Where(Wide10ACompat.IsMuting).ToHashSet();
        if (muting.Count == 0) { sets.UnionWith(members); return; }
        members.ExceptWith(muting);
        var part = new Grant();
        foreach (var id in members)
        {
            if (Stored(id) is not { } set) continue;
            if (IsTrue(set, "PermissionsModifyAllData")) part.Full = true;
            if (IsTrue(set, "PermissionsViewAllData")) part.ViewAllData = true;
            BySet.TryGetValue(id, out var d);
            AddWide7Access(grant, set, d);
        }
        foreach (var id in muting)
        {
            if (Stored(id) is not { } set) continue;
            if (IsTrue(set, "PermissionsModifyAllData")) part.Full = false;
            if (IsTrue(set, "PermissionsViewAllData")) part.ViewAllData = false;
        }
        grant.Full |= part.Full;
        grant.ViewAllData |= part.ViewAllData;

        var objects = new Dictionary<string, Crud>(StringComparer.OrdinalIgnoreCase);
        var objectRows = All("ObjectPermissions").ToList();
        foreach (var row in objectRows)
            if (members.Contains(DataCompatRuntime.AsId(row.get("ParentId"))) && LocalPermission(row.get("SobjectType")) is { Length: > 0 } target)
                objects[target] = objects.GetValueOrDefault(target) | Normalize(Bits(row));
        foreach (var row in objectRows)
            if (muting.Contains(DataCompatRuntime.AsId(row.get("ParentId"))) && LocalPermission(row.get("SobjectType")) is { Length: > 0 } target && objects.TryGetValue(target, out var held))
                objects[target] = held & ~Muted(Bits(row));
        foreach (var (target, crud) in objects)
            if (crud != Crud.None) grant.Objects[target] = grant.Objects.GetValueOrDefault(target) | crud;

        var fields = new Dictionary<string, Crud>(StringComparer.OrdinalIgnoreCase);
        var fieldRows = All("FieldPermissions").ToList();
        foreach (var row in fieldRows)
            if (members.Contains(DataCompatRuntime.AsId(row.get("ParentId"))) && LocalPermission(row.get("Field")) is { Length: > 0 } field)
            {
                var crud = IsTrue(row, "PermissionsEdit") ? Crud.Read | Crud.Edit : IsTrue(row, "PermissionsRead") ? Crud.Read : Crud.None;
                foreach (var key in ExpandField(field)) fields[key] = fields.GetValueOrDefault(key) | crud;
            }
        foreach (var row in fieldRows)
            if (muting.Contains(DataCompatRuntime.AsId(row.get("ParentId"))) && LocalPermission(row.get("Field")) is { Length: > 0 } field)
            {
                var muted = IsTrue(row, "PermissionsRead") ? Crud.Read | Crud.Edit : IsTrue(row, "PermissionsEdit") ? Crud.Edit : Crud.None;
                foreach (var key in ExpandField(field)) if (fields.TryGetValue(key, out var held)) fields[key] = held & ~muted;
            }
        foreach (var (key, crud) in fields)
            if (crud != Crud.None) grant.Fields[key] = grant.Fields.GetValueOrDefault(key) | crud;
    }

    private static Crud Bits(SObject row) =>
        (IsTrue(row, "PermissionsRead") ? Crud.Read : 0) | (IsTrue(row, "PermissionsCreate") ? Crud.Create : 0) | (IsTrue(row, "PermissionsEdit") ? Crud.Edit : 0) |
        (IsTrue(row, "PermissionsDelete") ? Crud.Delete : 0) | (IsTrue(row, "PermissionsViewAllRecords") ? Crud.ViewAll : 0) | (IsTrue(row, "PermissionsModifyAllRecords") ? Crud.ModifyAll : 0);

    // Muting a permission also mutes the permissions that depend on it.
    private static Crud Muted(Crud muted)
    {
        if ((muted & Crud.Read) != 0) return Crud.All | Crud.ViewAll | Crud.ModifyAll;
        if ((muted & Crud.Edit) != 0) muted |= Crud.Delete;
        if ((muted & (Crud.Delete | Crud.ViewAll)) != 0) muted |= Crud.ModifyAll;
        return muted;
    }
}

public static partial class ApexReflection
{
    // The transpiler renames an inner class that shares its name with a field.
    internal static string SourceName(ClrType t)
    {
        var name = ApexExceptions.QualifiedName(t);
        return t.IsNested && t.Name.EndsWith("_type", StringComparison.Ordinal) ? name[..^5] : name;
    }

    private static void IndexSourceNames(Dictionary<string, ClrType> index)
    {
        foreach (var t in index.Values.Where(t => t.IsNested && t.Name.EndsWith("_type", StringComparison.Ordinal)).ToArray())
            index.TryAdd(SourceName(t), t);
    }
}
