using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Apex.System;

public static partial class StatusCode
{
    public const string MISSING_ARGUMENT = "MISSING_ARGUMENT";
}

// Salesforce wording for DML on records that are missing or already deleted.
internal static class DmlErrors
{
    private static DmlException Fail(string op, int index, ID id, string code, string message)
    {
        var on = id == null ? $"row {index}" : $"row {index} with id {id}";
        var ex = new DmlException($"{op} failed. First exception on {on}; first error: {code}, {message}: []");
        ex.AddDmlError(index, id?.ToString(), new Database.Error { statusCode = code, message = message });
        return ex;
    }

    public static void CheckDelete(List<SObject> records, bool allOrNone)
    {
        if (!allOrNone || records == null || CorpusApiRuntime.IsDeletedHandler == null) return;
        for (var i = 0; i < records.Count; i++)
        {
            var id = records[i]?.Id;
            if (id != null && CorpusApiRuntime.IsDeletedHandler(id)) throw Fail("Delete", i, id, StatusCode.ENTITY_IS_DELETED, "entity is deleted");
        }
    }

    public static void CheckInsert(List<SObject> records, bool allOrNone)
    {
        if (!allOrNone || records == null) return;
        for (var i = 0; i < records.Count; i++)
            if (records[i]?.ApiName == "ContentVersion" && records[i].GetStoredField("VersionData") is Blob data && data.bytes().Length == 0)
                throw Fail("Insert", i, null, StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [VersionData]");
            else if (records[i]?.ApiName == "ContentVersion" && records[i].GetStoredField("PathOnClient") is string { Length: 0 })
                throw Fail("Insert", i, null, StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [PathOnClient]");
    }

    public static void CheckUpdate(List<SObject> records, bool allOrNone)
    {
        if (!allOrNone || records == null || CorpusApiRuntime.IsDeletedHandler == null) return;
        for (var i = 0; i < records.Count; i++)
            if (records[i] != null && records[i].Id == null) throw Fail("Update", i, null, StatusCode.MISSING_ARGUMENT, "Id not specified in an update call");
            else if (records[i]?.Id is { } id && CorpusApiRuntime.IsDeletedHandler(id)) throw Fail("Update", i, id, StatusCode.ENTITY_IS_DELETED, "entity is deleted");
    }

    public static T Run<T>(string op, List<SObject> records, Func<T> run)
    {
        try { return run(); }
        catch (DmlException e) when (e.Message == "Record does not exist" && records != null)
        {
            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];
                if (record == null) continue;
                if (record.Id == null)
                {
                    if (op == "Upsert") continue;
                    throw Fail(op, i, null, StatusCode.MISSING_ARGUMENT, $"Id not specified in an {op.ToLowerInvariant()} call");
                }
                if (CorpusApiRuntime.Stored(record.Id) == null) throw Fail(op, i, record.Id, StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
            }
            throw;
        }
    }
}

public partial class SObject
{
    private HashSet<string> stripped;
    internal string[] QueriedFields;

    internal void MarkStripped(string field) => (stripped ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(field);

    private void CheckStripped(string field)
    {
        if (stripped.Contains(field))
            throw new SObjectException($"SObject row was retrieved via SOQL without querying the requested field: {ApiName}.{field}");
    }

    // Remembers the selected fields so stripInaccessible also reports null ones.
    internal static void MarkQueried(string soql, List<SObject> rows)
    {
        if (rows.Count == 0 || rows[0] == null) return;
        var shape = SoqlCompat.Parse(soql);
        if (shape == null) return;
        var names = SoqlCompat.Split(shape.Select).Where(n => Regex.IsMatch(n, @"^[A-Za-z_]\w*$")).ToArray();
        foreach (var row in rows) if (row != null) { row.QueriedFields = names; row.NoteQueriedInputs(names); }
        DefaultQueriedFlags(names, rows);
        FillUserLicenseFlags(names, rows);
    }
}

public static partial class RecipesCompat
{
    // Blob.toString() on an absent REST body yields null in Apex.
    public static string BodyText(Blob body) => body?.toString();

    private static readonly Dictionary<string, (string Label, string Description, string[] Sets)> Groups = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string> Apps = new(StringComparer.OrdinalIgnoreCase);
    public static readonly Dictionary<string, decimal> ApiVersions = new(StringComparer.OrdinalIgnoreCase);
    public static readonly Dictionary<string, byte[]> Resources = new(StringComparer.OrdinalIgnoreCase);

    private static string Text(XElement root, string name) => root.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();

    public static void RegisterGroup(string name, string xml)
    {
        var root = XDocument.Parse(xml).Root;
        RememberMuting(name, root);
        Groups[name] = (Text(root, "label") ?? name, Text(root, "description"),
            root.Elements().Where(e => e.Name.LocalName == "permissionSets").Select(e => e.Value.Trim()).ToArray());
    }

    public static void RegisterApp(string name, string xml) => Apps[name] = Text(XDocument.Parse(xml).Root, "label") ?? name;

    public static void RegisterApiVersions(string packed)
    {
        foreach (var pair in packed.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=');
            if (decimal.TryParse(parts[1], global::System.Globalization.NumberStyles.Number, global::System.Globalization.CultureInfo.InvariantCulture, out var v)) ApiVersions[parts[0]] = v;
        }
    }

    public static readonly Dictionary<string, (string ContentType, string CacheControl)> ResourceMeta = new(StringComparer.OrdinalIgnoreCase);
    public static void RegisterResourceMeta(string name, string contentType, string cacheControl) => ResourceMeta[name] = (contentType, cacheControl);

    public static void RegisterResource(string name, string base64) => Resources[name] = Convert.FromBase64String(base64);

    private static SObject Put(string type, string prefix, int n, params (string Field, object Value)[] values)
    {
        var record = SchemaCatalog.NewSObject(type);
        record.Id = ID.valueOf(prefix + "RCP" + n.ToString("000000000"));
        foreach (var (field, value) in values) if (value != null) record.put(field, value);
        LocalDatabase.StoreHandler(record);
        return record;
    }

    private static string Prefix(string type) => SchemaCatalog.GetType(type).getKeyPrefix();

    internal static void SeedGroups(Dictionary<string, ID> sets)
    {
        var n = 0;
        var c = 0;
        foreach (var (name, g) in Groups.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            var group = Put("PermissionSetGroup", Prefix("PermissionSetGroup"), ++n, ("DeveloperName", name), ("MasterLabel", g.Label), ("Description", g.Description), ("Status", "Updated"), ("HasActivationRequired", false));
            Put("PermissionSet", "0PS", n, ("Name", name), ("Label", g.Label), ("Type", "Group"), ("PermissionSetGroupId", group.Id), ("IsOwnedByProfile", false), ("IsCustom", true));
            foreach (var set in g.Sets)
                if (sets.TryGetValue(set, out var id))
                    Put("PermissionSetGroupComponent", Prefix("PermissionSetGroupComponent"), ++c, ("PermissionSetGroupId", group.Id), ("PermissionSetId", id));
        }
        SeedMuting();
    }

    internal static void Prepare(string soql)
    {
        SeedQueues(soql);
        SeedPublicGroups(soql);
        SeedLibraryRights(soql);
        SeedNotificationTypes(soql);
        PrepareNotes(soql);
        SchemaCatalog.FillGated(soql);
        if (soql.IndexOf("AppMenuItem", StringComparison.OrdinalIgnoreCase) < 0 || CorpusApiRuntime.All("AppMenuItem").Any()) return;
        var n = 0;
        foreach (var (name, label) in Apps.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            n++;
            Put("AppMenuItem", Prefix("AppMenuItem"), n, ("Name", name), ("Label", label), ("ApplicationId", ID.valueOf("02u" + n.ToString("000000000000"))),
                ("Type", "TabSet"), ("SortOrder", n), ("IsVisible", true), ("IsAccessible", true));
        }
        SeedStandardApps(n);
    }

    private static string FileType(string ext) => ext?.ToLowerInvariant() switch
    {
        null or "" => "UNKNOWN",
        "docx" => "WORD_X", "doc" => "WORD", "xlsx" => "EXCEL_X", "xls" => "EXCEL", "pptx" => "POWER_POINT_X", "ppt" => "POWER_POINT",
        "txt" => "TEXT", "md" => "MARKDOWN", "eml" => "UNKNOWN", "mov" => "MOV", var e => KnownFileTypes.GetValueOrDefault(e) ?? e.ToUpperInvariant()
    };

    private static ID Insert(string type, params (string Field, object Value)[] values)
    {
        var record = SchemaCatalog.NewSObject(type);
        foreach (var (field, value) in values) if (value != null) record.put(field, value);
        return LocalDatabase.InsertHandler(new List<SObject> { record }, true)[0].getId();
    }

    // Side effects the platform applies when these records are inserted.
    internal static void AfterSave(SObject record, ID id)
    {
        switch (record.ApiName)
        {
            case "ContentVersion":
            {
                var v = CorpusApiRuntime.Stored(id);
                if (v == null || v.GetStoredField("IsLatest") != null) return;
                var path = v.GetStoredField("PathOnClient") as string ?? "";
                var dot = path.LastIndexOf('.');
                var ext = dot < 0 ? null : path.Substring(dot + 1).ToLowerInvariant();
                var type = FileType(ext);
                v.put("IsLatest", true);
                v.put("VersionNumber", "1");
                if (ext != null) v.put("FileExtension", ext);
                int? size = (v.GetStoredField("VersionData") as Blob)?.size();
                PrepareVersion(v, id, ref type, ref size);
                v.put("FileType", type);
                if (size != null) v.put("ContentSize", size);
                var modified = v.GetStoredField("ContentModifiedDate") ?? Datetime.now();
                v.put("ContentModifiedDate", modified);
                var docId = DataCompatRuntime.AsId(v.GetStoredField("ContentDocumentId"));
                if (docId == null)
                {
                    docId = Insert("ContentDocument", ("Title", v.GetStoredField("Title")), ("FileExtension", ext), ("FileType", type), ("ContentSize", size), ("ContentModifiedDate", modified), ("LatestPublishedVersionId", id));
                    v.put("ContentDocumentId", docId);
                    PublishVersion(v, docId, DataCompatRuntime.AsId(v.GetStoredField("FirstPublishLocationId")), true);
                    return;
                }
                var number = 1;
                foreach (var other in CorpusApiRuntime.All("ContentVersion"))
                    if (other.Id != id && DataCompatRuntime.AsId(other.GetStoredField("ContentDocumentId")) == docId) { other.put("IsLatest", false); number++; }
                v.put("VersionNumber", number.ToString());
                var doc = CorpusApiRuntime.Stored(docId);
                doc?.put("LatestPublishedVersionId", id);
                if (v.GetStoredField("Title") is { } title) doc?.put("Title", title);
                if (ext != null) doc?.put("FileExtension", ext);
                doc?.put("FileType", type);
                doc?.put("ContentModifiedDate", modified);
                if (size != null) doc?.put("ContentSize", size);
                PublishVersion(v, docId, null, false);
                return;
            }
            case "User":
            {
                var user = CorpusApiRuntime.Stored(id);
                if (user != null && user.GetStoredField("IsActive") == null) user.put("IsActive", true);
                return;
            }
            case "Attachment":
            case "Document":
            {
                var file = CorpusApiRuntime.Stored(id);
                if (file?.GetStoredField("Body") is Blob body) file.put("BodyLength", body.size());
                return;
            }
            case "ContentDistribution":
            {
                var d = CorpusApiRuntime.Stored(id);
                if (d == null || d.GetStoredField("ContentDownloadUrl") != null) return;
                var version = DataCompatRuntime.AsId(d.GetStoredField("ContentVersionId"));
                if (CorpusApiRuntime.Stored(version)?.GetStoredField("ContentDocumentId") is { } doc) d.put("ContentDocumentId", doc);
                d.put("ContentDownloadUrl", $"https://moxygen-sharp.my.salesforce.com/sfc/dist/version/download/?d={id}&ids={version}");
                d.put("DistributionPublicUrl", $"https://moxygen-sharp.my.salesforce.com/sfc/p/{id}");
                return;
            }
            case "EmailMessage":
                if (record.Id != null && CorpusApiRuntime.All("EmailMessageRelation").Any(r => DataCompatRuntime.AsId(r.GetStoredField("EmailMessageId")) == id)) return;
                foreach (var (field, kind) in new[] { ("ToIds", "ToAddress"), ("CcIds", "CcAddress"), ("BccIds", "BccAddress") })
                    foreach (var who in GeneratedFieldAccess.Strings(record.GetStoredField(field)) ?? new List<string>())
                        Insert("EmailMessageRelation", ("EmailMessageId", id), ("RelationId", who), ("RelationType", kind));
                return;
        }
    }
}
