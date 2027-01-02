using System.Text.RegularExpressions;
using System.Xml.Linq;
using AccessLevel = Apex.System.System.AccessLevel;

namespace Apex.System
{
// From API 67.0 on, SOQL and DML default to user mode.
public static class Wide7ACompat
{
    private static readonly Regex Mode = new(@"(?:\s+|(?<=[\'\)]))WITH\s+(USER_MODE|SYSTEM_MODE|SECURITY_ENFORCED)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string UserQuery(string soql)
    {
        if (string.IsNullOrEmpty(soql) || !SecurityRuntime.HasRunAsUser) return soql;
        if (soql.IndexOf("with", StringComparison.OrdinalIgnoreCase) >= 0 && Mode.IsMatch(DataCompatRuntime.Mask(soql))) return soql;
        return soql + " WITH USER_MODE";
    }

    internal static AccessLevel Default(string soql) =>
        soql != null && soql.IndexOf("with", StringComparison.OrdinalIgnoreCase) >= 0 && Mode.Match(DataCompatRuntime.Mask(soql)) is { Success: true } m && !m.Groups[1].Value.Equals("USER_MODE", StringComparison.OrdinalIgnoreCase)
            ? AccessLevel.SYSTEM_MODE : AccessLevel.USER_MODE;
}

public static partial class SecurityRuntime
{
    private sealed partial class Definition
    {
        public readonly HashSet<string> ViewAllFields = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> MetadataTypes = new(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed partial class Grant
    {
        public bool Standard;
        public bool ViewSetup;
        public bool AllMetadata;
        public readonly HashSet<string> ViewAllFields = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> MetadataTypes = new(StringComparer.OrdinalIgnoreCase);
    }

    private static void ReadWide7Access(Definition d, XElement root)
    {
        ReadWide9Access(d, root);
        ReadWide17DAccess(d, root);
        foreach (var node in root.Elements())
        {
            if (node.Name.LocalName == "objectPermissions" && Flag(node, "viewAllFields") && Text(node, "object") is { } target) d.ViewAllFields.Add(ProjectNamespace.Local(target));
            else if (node.Name.LocalName == "customMetadataTypeAccesses" && Flag(node, "enabled") && Text(node, "name") is { } type) d.MetadataTypes.Add(ProjectNamespace.Local(type));
        }
    }

    private static void AddWide7Access(Grant grant, SObject set, Definition d)
    {
        AddEventLogAccess(grant, set, d);
        AddWide17DAccess(grant, set, d);
        if (set.GetStoredField("PermissionsViewSetup") is true) grant.ViewSetup = true;
        AddWide9Access(grant, set, d);
        if (d == null) return;
        grant.Standard |= d.Standard;
        grant.ViewSetup |= d.Standard || d.UserPermissions.Contains("ViewSetup") || d.UserPermissions.Contains("CustomizeApplication");
        grant.AllMetadata |= d.UserPermissions.Contains("CustomizeApplication");
        grant.ViewAllFields.UnionWith(d.ViewAllFields);
        grant.MetadataTypes.UnionWith(d.MetadataTypes);
    }

    // The built-in Read Only profile reads what Standard User can read.
    private static Definition ReadOnlyDefinition()
    {
        var d = StandardDefinition("Read Only");
        foreach (var name in d.Objects.Keys.ToList()) d.Objects[name] = Crud.Read;
        return d;
    }

    private const Crud Rcu = Crud.Read | Crud.Create | Crud.Edit;

    // Objects governed by object permissions whose fields stay open, with the access Standard User holds.
    private static readonly Dictionary<string, Crud> ExtraPermissioned = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Location"] = Rcu, ["Individual"] = Crud.All, ["ListEmail"] = Crud.All, ["Idea"] = Crud.Read | Crud.Create,
        ["OperatingHours"] = Rcu, ["ServiceResource"] = Rcu, ["WorkType"] = Rcu, ["ServiceTerritory"] = Rcu, ["ServiceAppointment"] = Rcu,
        ["TimeSlot"] = Rcu, ["WorkTypeGroup"] = Rcu
    };

    private static Crud? ExtraAccess(Grant grant, string name)
    {
        if (name.EndsWith("__mdt", StringComparison.OrdinalIgnoreCase))
            return grant.AllMetadata || grant.MetadataTypes.Contains(name) ? Crud.All : Crud.None;
        if (SettingAccess(grant, name) is { } setting) return setting;
        if (Same(name, "SetupAuditTrail")) return grant.ViewSetup || grant.ViewAllData ? Crud.Read : Crud.None;
        if (!ExtraPermissioned.TryGetValue(name, out var standard)) return Wide9Access(grant, name);
        if (Same(name, "TimeSlot") && grant.Objects.TryGetValue("OperatingHours", out var hours)) return hours;
        var crud = grant.Standard ? standard : Crud.None;
        return grant.ViewAllData ? crud | Crud.Read | Crud.ViewAll : crud;
    }

    internal static bool IsGoverned(string name) => Governed(name) || Inherited.ContainsKey(name) || ExtraPermissioned.ContainsKey(name);
}

public static partial class SharingRuntime
{
    private static readonly Dictionary<string, string> External = new(StringComparer.OrdinalIgnoreCase);

    public static void RegisterExternal(string name, string model)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(model)) return;
        External[ProjectNamespace.Local(name)] = model.Trim();
    }

    internal static string ExternalModelName(string name)
    {
        var model = ModelName(name);
        if (model == null) return null;
        if (External.TryGetValue(name, out var declared)) return declared;
        return model == "ControlledByParent" ? model : "Private";
    }

    // Organization reports org-wide defaults in its own vocabulary.
    public static void FillOrganization(SObject organization)
    {
        foreach (var name in new[] { "Account", "Contact", "Opportunity", "Lead", "Case", "Campaign", "Pricebook" })
        {
            var model = ModelName(name == "Pricebook" ? "Pricebook2" : name);
            organization.put("Default" + name + "Access", model switch
            {
                "Private" => "None", "ReadWrite" => "Edit", "ReadWriteTransfer" => "ReadEditTransfer", "FullAccess" => "All", _ => model
            });
        }

        organization.put("DefaultCalendarAccess", "HideDetailsInsert");
    }
}

internal static partial class SecurityEnforcement
{
    private static readonly Regex BareCount = new(@"^\s*COUNT\s*\(\s*\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // A COUNT() over an unreadable object fails with a SecurityException.
    private static void CheckCount(SecurityRuntime.Grant grant, string target, string list, bool inline)
    {
        if (inline && BareCount.IsMatch(list) && !SecurityRuntime.Can(grant, target, AccessOp.Read))
            throw CountDenied(target);
    }

    private static string FieldsMessage(string target) => $"Operation failed due to fields being inaccessible on Sobject {target}, check errors on Exception or Result!";

    private static Database.Error FieldsDenied(string target, IEnumerable<string> fields)
    {
        var list = fields.ToList();
        var error = new Database.Error
        {
            statusCode = StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY,
            message = FieldsMessage(target) + "  fieldNames: " + string.Join(",", list)
        };
        foreach (var field in list) error.AddField(field);
        return error;
    }

    // Publishing a file to a record needs access to that record.
    private static Database.Error CheckParent(SecurityRuntime.Grant grant, Dml dml, string target, SObject record)
    {
        if (dml != Dml.Insert) return null;
        var field = target == "ContentVersion" ? "FirstPublishLocationId" : target == "ContentDocumentLink" ? "LinkedEntityId" : null;
        if (field == null) return null;
        ID id;
        try { id = DataCompatRuntime.AsId(record.Peek(field)); }
        catch (global::System.Exception) { return null; }
        var parent = id == null ? null : SchemaCatalog.TypeFromId(id)?.ToString();
        if (parent == null || !SecurityRuntime.IsGoverned(parent) || SecurityRuntime.Can(grant, parent, AccessOp.Read)) return null;
        return new Database.Error { statusCode = StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, message = "insufficient access rights on entity: " + parent };
    }

    // A user who can read an object but not change it gets a different refusal than one who cannot see it.
    private static Database.Error Refusal(SecurityRuntime.Grant grant, Dml dml, string target, SObject record, Database.Error error, bool typed)
    {
        var readable = SecurityRuntime.Can(grant, target, AccessOp.Read);
        if (!readable && (typed || dml is not (Dml.Undelete or Dml.Upsert))) return error;
        switch (dml)
        {
            case Dml.Insert or Dml.Update or Dml.Delete:
                return new Database.Error { statusCode = StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, message = $"DML operation {dml.ToString().ToUpperInvariant()} not allowed on {target}" };
            case Dml.Undelete:
                return readable
                    ? new Database.Error { statusCode = StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, message = "Entity type is not undeletable" }
                    : new Database.Error { statusCode = "INVALID_ID_FIELD", message = "invalid record id" };
            case Dml.Upsert:
                var fields = record.getPopulatedFieldsAsMap().Keys.Select(k => SecurityRuntime.FieldOf(target, k)).Where(f => f != null && f.SchemaCreateable).Select(f => f.getName()).ToList();
                return FieldsDenied(target, fields.Count > 0 ? fields : new List<string> { "Id" });
            default:
                return error;
        }
    }

    private static bool Typed(IEnumerable<SObject> records) =>
        records is not List<SObject> list || list.Converted || ApexCovariance.RootOf(list).ElementType != typeof(SObject);

    private static global::System.Exception Denied(Dml dml, int index, SObject record, Database.Error error, int rows)
    {
        Limits.recordDml(rows);
        if (error.message.StartsWith("DML operation ", StringComparison.Ordinal)) return new TypeException(error.message);
        if (!error.message.StartsWith("Access to entity ", StringComparison.Ordinal)) return Failure(dml, index, record, error);
        return new SecurityException(error.message);
    }
}

// Target of Database calls in classes that use API 67.0 or later.
public partial class List<T>
{
    // Set when a typed list was copied into a List<SObject>.
    internal bool Converted;
}

public static class UserModeDatabase
{
    private const AccessLevel U = AccessLevel.USER_MODE;

    public static QueryRows query(string query) => Database.query(query, Wide7ACompat.Default(query));
    public static QueryRows query(string query, AccessLevel level) => Database.query(query, level);
    public static QueryRows query(string query, AccessLevel? level) => Database.query(query, level);
    public static int countQuery(string query) => Database.countQuery(SecurityEnforcement.Prepare(query, Wide7ACompat.Default(query), true), Wide7ACompat.Default(query));
    public static int countQuery(string query, AccessLevel level) => Database.countQuery(query, level);
    public static int countQuery(string query, AccessLevel? level) => Database.countQuery(query, level);
    public static Database.QueryLocator getQueryLocator(string query) => Database.getQueryLocator(query, Wide7ACompat.Default(query));
    public static Database.QueryLocator getQueryLocator(string query, AccessLevel level) => Database.getQueryLocator(query, level);
    public static Database.QueryLocator getQueryLocator(string query, AccessLevel? level) => Database.getQueryLocator(query, level);
    public static Database.QueryLocator getQueryLocator(IEnumerable<SObject> rows) => Database.getQueryLocator(rows);
    public static Database.QueryLocator getQueryLocator(IEnumerable<SObject> rows, AccessLevel level) => Database.getQueryLocator(rows, level);
    public static Database.QueryLocator getQueryLocator(IEnumerable<SObject> rows, AccessLevel? level) => Database.getQueryLocator(rows, level);

    public static Database.UpsertResult upsert(SObject record, string key) => upsert(new List<SObject> { record }, key, true).get(0);
    public static List<Database.UpsertResult> upsert(List<SObject> records, string key, bool allOrNone) =>
        SecurityEnforcement.Run(SecurityEnforcement.Dml.Upsert, records, allOrNone, U, r => Database.upsert(r, key, allOrNone), key);

    public static Database.SaveResult insert(SObject record, AccessLevel accessLevel) => Database.insert(record, accessLevel);
    public static Database.SaveResult insert(SObject record, AccessLevel? accessLevel) => Database.insert(record, accessLevel);
    public static Database.SaveResult insert(SObject record) => SecurityRuntime.HasRunAsUser ? Database.insert(record, U) : Database.insert(record);
    public static List<Database.SaveResult> insert(List<SObject> records, AccessLevel accessLevel) => Database.insert(records, accessLevel);
    public static List<Database.SaveResult> insert(List<SObject> records, AccessLevel? accessLevel) => Database.insert(records, accessLevel);
    public static List<Database.SaveResult> insert(List<SObject> records) => SecurityRuntime.HasRunAsUser ? Database.insert(records, U) : Database.insert(records);
    public static Database.SaveResult insert(SObject record, bool allOrNone, AccessLevel accessLevel) => Database.insert(record, allOrNone, accessLevel);
    public static Database.SaveResult insert(SObject record, bool allOrNone, AccessLevel? accessLevel) => Database.insert(record, allOrNone, accessLevel);
    public static Database.SaveResult insert(SObject record, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.insert(record, allOrNone, U) : Database.insert(record, allOrNone);
    public static List<Database.SaveResult> insert(List<SObject> records, bool allOrNone, AccessLevel accessLevel) => Database.insert(records, allOrNone, accessLevel);
    public static List<Database.SaveResult> insert(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => Database.insert(records, allOrNone, accessLevel);
    public static List<Database.SaveResult> insert(List<SObject> records, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.insert(records, allOrNone, U) : Database.insert(records, allOrNone);
    public static Database.SaveResult insert(SObject record, Database.DMLOptions options, AccessLevel accessLevel) => Database.insert(record, options, accessLevel);
    public static Database.SaveResult insert(SObject record, Database.DMLOptions options, AccessLevel? accessLevel) => Database.insert(record, options, accessLevel);
    public static Database.SaveResult insert(SObject record, Database.DMLOptions options) => SecurityRuntime.HasRunAsUser ? Database.insert(record, options, U) : Database.insert(record, options);
    public static List<Database.SaveResult> insert(List<SObject> records, Database.DMLOptions options, AccessLevel accessLevel) => Database.insert(records, options, accessLevel);
    public static List<Database.SaveResult> insert(List<SObject> records, Database.DMLOptions options, AccessLevel? accessLevel) => Database.insert(records, options, accessLevel);
    public static List<Database.SaveResult> insert(List<SObject> records, Database.DMLOptions options) => SecurityRuntime.HasRunAsUser ? Database.insert(records, options, U) : Database.insert(records, options);
    public static Database.SaveResult update(SObject record, AccessLevel accessLevel) => Database.update(record, accessLevel);
    public static Database.SaveResult update(SObject record, AccessLevel? accessLevel) => Database.update(record, accessLevel);
    public static Database.SaveResult update(SObject record) => SecurityRuntime.HasRunAsUser ? Database.update(record, U) : Database.update(record);
    public static List<Database.SaveResult> update(List<SObject> records, AccessLevel accessLevel) => Database.update(records, accessLevel);
    public static List<Database.SaveResult> update(List<SObject> records, AccessLevel? accessLevel) => Database.update(records, accessLevel);
    public static List<Database.SaveResult> update(List<SObject> records) => SecurityRuntime.HasRunAsUser ? Database.update(records, U) : Database.update(records);
    public static Database.SaveResult update(SObject record, bool allOrNone, AccessLevel accessLevel) => Database.update(record, allOrNone, accessLevel);
    public static Database.SaveResult update(SObject record, bool allOrNone, AccessLevel? accessLevel) => Database.update(record, allOrNone, accessLevel);
    public static Database.SaveResult update(SObject record, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.update(record, allOrNone, U) : Database.update(record, allOrNone);
    public static List<Database.SaveResult> update(List<SObject> records, bool allOrNone, AccessLevel accessLevel) => Database.update(records, allOrNone, accessLevel);
    public static List<Database.SaveResult> update(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => Database.update(records, allOrNone, accessLevel);
    public static List<Database.SaveResult> update(List<SObject> records, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.update(records, allOrNone, U) : Database.update(records, allOrNone);
    public static Database.SaveResult update(SObject record, Database.DMLOptions options, AccessLevel accessLevel) => Database.update(record, options, accessLevel);
    public static Database.SaveResult update(SObject record, Database.DMLOptions options, AccessLevel? accessLevel) => Database.update(record, options, accessLevel);
    public static Database.SaveResult update(SObject record, Database.DMLOptions options) => SecurityRuntime.HasRunAsUser ? Database.update(record, options, U) : Database.update(record, options);
    public static List<Database.SaveResult> update(List<SObject> records, Database.DMLOptions options, AccessLevel accessLevel) => Database.update(records, options, accessLevel);
    public static List<Database.SaveResult> update(List<SObject> records, Database.DMLOptions options, AccessLevel? accessLevel) => Database.update(records, options, accessLevel);
    public static List<Database.SaveResult> update(List<SObject> records, Database.DMLOptions options) => SecurityRuntime.HasRunAsUser ? Database.update(records, options, U) : Database.update(records, options);
    public static Database.UpsertResult upsert(SObject record, AccessLevel accessLevel) => Database.upsert(record, accessLevel);
    public static Database.UpsertResult upsert(SObject record, AccessLevel? accessLevel) => Database.upsert(record, accessLevel);
    public static Database.UpsertResult upsert(SObject record) => SecurityRuntime.HasRunAsUser ? Database.upsert(record, U) : Database.upsert(record);
    public static List<Database.UpsertResult> upsert(List<SObject> records, AccessLevel accessLevel) => Database.upsert(records, accessLevel);
    public static List<Database.UpsertResult> upsert(List<SObject> records, AccessLevel? accessLevel) => Database.upsert(records, accessLevel);
    public static List<Database.UpsertResult> upsert(List<SObject> records) => SecurityRuntime.HasRunAsUser ? Database.upsert(records, U) : Database.upsert(records);
    public static Database.UpsertResult upsert(SObject record, bool allOrNone, AccessLevel accessLevel) => Database.upsert(record, allOrNone, accessLevel);
    public static Database.UpsertResult upsert(SObject record, bool allOrNone, AccessLevel? accessLevel) => Database.upsert(record, allOrNone, accessLevel);
    public static Database.UpsertResult upsert(SObject record, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.upsert(record, allOrNone, U) : Database.upsert(record, allOrNone);
    public static List<Database.UpsertResult> upsert(List<SObject> records, bool allOrNone, AccessLevel accessLevel) => Database.upsert(records, allOrNone, accessLevel);
    public static List<Database.UpsertResult> upsert(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => Database.upsert(records, allOrNone, accessLevel);
    public static List<Database.UpsertResult> upsert(List<SObject> records, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.upsert(records, allOrNone, U) : Database.upsert(records, allOrNone);
    public static Database.UpsertResult upsert(SObject record, SObjectField field, AccessLevel accessLevel) => Database.upsert(record, field, accessLevel);
    public static Database.UpsertResult upsert(SObject record, SObjectField field, AccessLevel? accessLevel) => Database.upsert(record, field, accessLevel);
    public static Database.UpsertResult upsert(SObject record, SObjectField field) => SecurityRuntime.HasRunAsUser ? Database.upsert(record, field, U) : Database.upsert(record, field);
    public static List<Database.UpsertResult> upsert(List<SObject> records, SObjectField field, AccessLevel accessLevel) => Database.upsert(records, field, accessLevel);
    public static List<Database.UpsertResult> upsert(List<SObject> records, SObjectField field, AccessLevel? accessLevel) => Database.upsert(records, field, accessLevel);
    public static List<Database.UpsertResult> upsert(List<SObject> records, SObjectField field) => SecurityRuntime.HasRunAsUser ? Database.upsert(records, field, U) : Database.upsert(records, field);
    public static Database.UpsertResult upsert(SObject record, SObjectField field, bool allOrNone, AccessLevel accessLevel) => Database.upsert(record, field, allOrNone, accessLevel);
    public static Database.UpsertResult upsert(SObject record, SObjectField field, bool allOrNone, AccessLevel? accessLevel) => Database.upsert(record, field, allOrNone, accessLevel);
    public static Database.UpsertResult upsert(SObject record, SObjectField field, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.upsert(record, field, allOrNone, U) : Database.upsert(record, field, allOrNone);
    public static List<Database.UpsertResult> upsert(List<SObject> records, SObjectField field, bool allOrNone, AccessLevel accessLevel) => Database.upsert(records, field, allOrNone, accessLevel);
    public static List<Database.UpsertResult> upsert(List<SObject> records, SObjectField field, bool allOrNone, AccessLevel? accessLevel) => Database.upsert(records, field, allOrNone, accessLevel);
    public static List<Database.UpsertResult> upsert(List<SObject> records, SObjectField field, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.upsert(records, field, allOrNone, U) : Database.upsert(records, field, allOrNone);
    public static Database.DeleteResult delete(SObject record, AccessLevel accessLevel) => Database.delete(record, accessLevel);
    public static Database.DeleteResult delete(SObject record, AccessLevel? accessLevel) => Database.delete(record, accessLevel);
    public static Database.DeleteResult delete(SObject record) => SecurityRuntime.HasRunAsUser ? Database.delete(record, U) : Database.delete(record);
    public static List<Database.DeleteResult> delete(List<SObject> records, AccessLevel accessLevel) => Database.delete(records, accessLevel);
    public static List<Database.DeleteResult> delete(List<SObject> records, AccessLevel? accessLevel) => Database.delete(records, accessLevel);
    public static List<Database.DeleteResult> delete(List<SObject> records) => SecurityRuntime.HasRunAsUser ? Database.delete(records, U) : Database.delete(records);
    public static Database.DeleteResult delete(SObject record, bool allOrNone, AccessLevel accessLevel) => Database.delete(record, allOrNone, accessLevel);
    public static Database.DeleteResult delete(SObject record, bool allOrNone, AccessLevel? accessLevel) => Database.delete(record, allOrNone, accessLevel);
    public static Database.DeleteResult delete(SObject record, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.delete(record, allOrNone, U) : Database.delete(record, allOrNone);
    public static List<Database.DeleteResult> delete(List<SObject> records, bool allOrNone, AccessLevel accessLevel) => Database.delete(records, allOrNone, accessLevel);
    public static List<Database.DeleteResult> delete(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => Database.delete(records, allOrNone, accessLevel);
    public static List<Database.DeleteResult> delete(List<SObject> records, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.delete(records, allOrNone, U) : Database.delete(records, allOrNone);
    public static Database.DeleteResult delete(ID id, AccessLevel accessLevel) => Database.delete(id, accessLevel);
    public static Database.DeleteResult delete(ID id, AccessLevel? accessLevel) => Database.delete(id, accessLevel);
    public static Database.DeleteResult delete(ID id) => SecurityRuntime.HasRunAsUser ? Database.delete(id, U) : Database.delete(id);
    public static Database.DeleteResult delete(ID id, bool allOrNone, AccessLevel accessLevel) => Database.delete(id, allOrNone, accessLevel);
    public static Database.DeleteResult delete(ID id, bool allOrNone, AccessLevel? accessLevel) => Database.delete(id, allOrNone, accessLevel);
    public static Database.DeleteResult delete(ID id, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.delete(id, allOrNone, U) : Database.delete(id, allOrNone);
    public static List<Database.DeleteResult> delete(List<ID> ids, AccessLevel accessLevel) => Database.delete(ids, accessLevel);
    public static List<Database.DeleteResult> delete(List<ID> ids, AccessLevel? accessLevel) => Database.delete(ids, accessLevel);
    public static List<Database.DeleteResult> delete(List<ID> ids) => SecurityRuntime.HasRunAsUser ? Database.delete(ids, U) : Database.delete(ids);
    public static List<Database.DeleteResult> delete(List<ID> ids, bool allOrNone, AccessLevel accessLevel) => Database.delete(ids, allOrNone, accessLevel);
    public static List<Database.DeleteResult> delete(List<ID> ids, bool allOrNone, AccessLevel? accessLevel) => Database.delete(ids, allOrNone, accessLevel);
    public static List<Database.DeleteResult> delete(List<ID> ids, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.delete(ids, allOrNone, U) : Database.delete(ids, allOrNone);
    public static Database.UndeleteResult undelete(SObject record, AccessLevel accessLevel) => Database.undelete(record, accessLevel);
    public static Database.UndeleteResult undelete(SObject record, AccessLevel? accessLevel) => Database.undelete(record, accessLevel);
    public static Database.UndeleteResult undelete(SObject record) => SecurityRuntime.HasRunAsUser ? Database.undelete(record, U) : Database.undelete(record);
    public static List<Database.UndeleteResult> undelete(List<SObject> records, AccessLevel accessLevel) => Database.undelete(records, accessLevel);
    public static List<Database.UndeleteResult> undelete(List<SObject> records, AccessLevel? accessLevel) => Database.undelete(records, accessLevel);
    public static List<Database.UndeleteResult> undelete(List<SObject> records) => SecurityRuntime.HasRunAsUser ? Database.undelete(records, U) : Database.undelete(records);
    public static Database.UndeleteResult undelete(SObject record, bool allOrNone, AccessLevel accessLevel) => Database.undelete(record, allOrNone, accessLevel);
    public static Database.UndeleteResult undelete(SObject record, bool allOrNone, AccessLevel? accessLevel) => Database.undelete(record, allOrNone, accessLevel);
    public static Database.UndeleteResult undelete(SObject record, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.undelete(record, allOrNone, U) : Database.undelete(record, allOrNone);
    public static List<Database.UndeleteResult> undelete(List<SObject> records, bool allOrNone, AccessLevel accessLevel) => Database.undelete(records, allOrNone, accessLevel);
    public static List<Database.UndeleteResult> undelete(List<SObject> records, bool allOrNone, AccessLevel? accessLevel) => Database.undelete(records, allOrNone, accessLevel);
    public static List<Database.UndeleteResult> undelete(List<SObject> records, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.undelete(records, allOrNone, U) : Database.undelete(records, allOrNone);
    public static Database.UndeleteResult undelete(ID id, AccessLevel accessLevel) => Database.undelete(id, accessLevel);
    public static Database.UndeleteResult undelete(ID id, AccessLevel? accessLevel) => Database.undelete(id, accessLevel);
    public static Database.UndeleteResult undelete(ID id) => SecurityRuntime.HasRunAsUser ? Database.undelete(id, U) : Database.undelete(id);
    public static Database.UndeleteResult undelete(ID id, bool allOrNone, AccessLevel accessLevel) => Database.undelete(id, allOrNone, accessLevel);
    public static Database.UndeleteResult undelete(ID id, bool allOrNone, AccessLevel? accessLevel) => Database.undelete(id, allOrNone, accessLevel);
    public static Database.UndeleteResult undelete(ID id, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.undelete(id, allOrNone, U) : Database.undelete(id, allOrNone);
    public static List<Database.UndeleteResult> undelete(List<ID> ids, AccessLevel accessLevel) => Database.undelete(ids, accessLevel);
    public static List<Database.UndeleteResult> undelete(List<ID> ids, AccessLevel? accessLevel) => Database.undelete(ids, accessLevel);
    public static List<Database.UndeleteResult> undelete(List<ID> ids) => SecurityRuntime.HasRunAsUser ? Database.undelete(ids, U) : Database.undelete(ids);
    public static List<Database.UndeleteResult> undelete(List<ID> ids, bool allOrNone, AccessLevel accessLevel) => Database.undelete(ids, allOrNone, accessLevel);
    public static List<Database.UndeleteResult> undelete(List<ID> ids, bool allOrNone, AccessLevel? accessLevel) => Database.undelete(ids, allOrNone, accessLevel);
    public static List<Database.UndeleteResult> undelete(List<ID> ids, bool allOrNone) => SecurityRuntime.HasRunAsUser ? Database.undelete(ids, allOrNone, U) : Database.undelete(ids, allOrNone);
}
}

namespace Apex.ApexSharp
{
using Apex.System;

// Targets of `insert as system` and the other system-mode DML statements in API 67.0 classes.
public static partial class Soql
{
    public static void insertAsSystem<T>(T record) where T : SObject => insert(record);
    public static void insertAsSystem<T>(Apex.System.List<T> records) where T : SObject => insert(records);
    public static void insertAsSystem<T>(QueryList<T> records) where T : SObject => insert(records);
    public static void updateAsSystem<T>(T record) where T : SObject => update(record);
    public static void updateAsSystem<T>(Apex.System.List<T> records) where T : SObject => update(records);
    public static void updateAsSystem<T>(QueryList<T> records) where T : SObject => update(records);
    public static void upsertAsSystem<T>(T record) where T : SObject => upsert(record);
    public static void upsertAsSystem<T>(Apex.System.List<T> records) where T : SObject => upsert(records);
    public static void upsertAsSystem<T>(QueryList<T> records) where T : SObject => upsert(records);
    public static void deleteAsSystem<T>(T record) where T : SObject => delete(record);
    public static void deleteAsSystem<T>(Apex.System.List<T> records) where T : SObject => delete(records);
    public static void deleteAsSystem<T>(QueryList<T> records) where T : SObject => delete(records);
    public static void undeleteAsSystem<T>(T record) where T : SObject => undelete(record);
    public static void undeleteAsSystem<T>(Apex.System.List<T> records) where T : SObject => undelete(records);
    public static void undeleteAsSystem<T>(QueryList<T> records) where T : SObject => undelete(records);
    public static void upsertAsSystem<T>(T record, string key) where T : SObject => upsert(record, key);
    public static void upsertAsSystem<T>(Apex.System.List<T> records, string key) where T : SObject => upsert(records, key);
    public static void upsertAsSystem<T>(QueryList<T> records, string key) where T : SObject => upsert(records, key);
    public static void mergeAsSystem(SObject master, SObject duplicate) => merge(master, duplicate);
    public static void mergeAsSystem(SObject master, ID duplicate) => merge(master, duplicate);
    public static void mergeAsSystem<T>(SObject master, Apex.System.List<T> duplicates) where T : SObject => merge(master, duplicates);
    public static void mergeAsSystem(SObject master, Apex.System.List<ID> duplicates) => merge(master, duplicates);
}
}
