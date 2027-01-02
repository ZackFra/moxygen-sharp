namespace Apex.System;

// Access to files and libraries follows ownership, file links and library membership.
public static partial class SharingRuntime
{
    internal const string FileDenied = "You do not have the level of access necessary to perform the operation you requested. Please contact the owner of the record or your administrator if access is necessary.";

    internal sealed partial class Viewer
    {
        private Dictionary<ID, global::System.Collections.Generic.List<SObject>> fileLinks, memberships;

        private static Dictionary<ID, global::System.Collections.Generic.List<SObject>> Grouped(string type, string field)
        {
            var map = new Dictionary<ID, global::System.Collections.Generic.List<SObject>>();
            foreach (var row in CorpusApiRuntime.All(type))
            {
                if (Id(row, field) is not { } key) continue;
                if (!map.TryGetValue(key, out var list)) map[key] = list = new();
                list.Add(row);
            }
            return map;
        }

        private static bool Right(SObject permission, string right) => GeneratedFieldAccess.Flag(permission?.GetStoredField("Permissions" + right)) == true;

        internal ShareLevel Library(ID library)
        {
            var w = SecurityRuntime.Stored(library);
            if (w == null || Id(w, "CreatedById") == User) return ShareLevel.All;
            memberships ??= Grouped("ContentWorkspaceMember", "ContentWorkspaceId");
            var level = ShareLevel.None;
            foreach (var m in memberships.GetValueOrDefault(library) ?? new())
            {
                var who = Id(m, "MemberId");
                if (who == null || who != User && !(who.to15().StartsWith("00G", StringComparison.Ordinal) && Groups().Contains(who))) continue;
                var p = SecurityRuntime.Stored(Id(m, "ContentWorkspacePermissionId"));
                var granted = p == null || Right(p, "ManageWorkspace") ? ShareLevel.All
                    : Right(p, "DeleteContent") ? ShareLevel.Delete
                    : Right(p, "AddContent") ? ShareLevel.Edit : ShareLevel.Read;
                if (granted > level) level = granted;
            }
            return level;
        }

        internal ShareLevel File(SObject record)
        {
            if (record.ApiName == "ContentWorkspace") return Library(record.Id);
            var doc = record.ApiName == "ContentDocument" ? record : SecurityRuntime.Stored(Id(record, "ContentDocumentId"));
            if (doc == null) return ShareLevel.All;
            var owner = Id(doc, "OwnerId");
            if (owner == null || owner == User || Below(owner)) return ShareLevel.All;
            fileLinks ??= Grouped("ContentDocumentLink", "ContentDocumentId");
            var level = ShareLevel.None;
            foreach (var link in fileLinks.GetValueOrDefault(doc.Id) ?? new())
            {
                var target = Id(link, "LinkedEntityId");
                if (target == null || target == owner) continue;
                var share = (Convert.ToString(link.GetStoredField("ShareType")) ?? "V").ToUpperInvariant();
                ShareLevel granted;
                switch (target.to15()[..3])
                {
                    case "005": granted = target != User ? ShareLevel.None : share == "C" ? ShareLevel.Edit : ShareLevel.Read; break;
                    case "00D": granted = share == "C" ? ShareLevel.Edit : ShareLevel.Read; break;
                    case "058": granted = Library(target); break;
                    default:
                        var parent = SecurityRuntime.Stored(target);
                        var on = parent == null ? ShareLevel.All : Of(parent);
                        granted = on < ShareLevel.Read ? ShareLevel.None : share == "I" ? on : share == "C" ? ShareLevel.Edit : ShareLevel.Read;
                        break;
                }
                if (granted > level) level = granted;
            }
            return level;
        }
    }

    private static Map<ID, SObject> FilterFiles(SObjectType type, Map<ID, SObject> rows)
    {
        if (rows.Count == 0 || type.ToString() is not ("ContentDocument" or "ContentVersion" or "ContentWorkspace")) return rows;
        var kept = new Map<ID, SObject>();
        foreach (var pair in rows)
            if (pair.Value == null || active.File(pair.Value) >= ShareLevel.Read) kept.put(pair.Key, pair.Value);
        return kept;
    }

    // File rights follow the sharing mode of the calling class; SYSTEM_MODE alone does not lift them.
    private static Viewer FileViewer() => Current(false);

    internal static Database.Error CheckFileInsert(SObject version, ID doc, ID target)
    {
        if (doc == null && (target == null || !target.to15().StartsWith("058", StringComparison.Ordinal))) return null;
        if (FileViewer() is not { } viewer) return null;
        if (doc == null)
            return viewer.Library(target) < ShareLevel.Edit ? RecipesCompat.FileError(StatusCode.INVALID_ID_FIELD, "You must specify a FirstPublishLocation where you have publish permission.", "FirstPublishLocationId") : null;
        if (SecurityRuntime.Stored(doc) is not { ApiName: "ContentDocument" } stored) return null;
        var level = viewer.File(stored);
        if (level >= ShareLevel.Edit) return null;
        return RecipesCompat.FileError(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY,
            level < ShareLevel.Read ? "insufficient access rights on cross-reference id: " + stored.Id.to15() : FileDenied);
    }

    private static List<T> FileDml<T>(List<SObject> records, bool allOrNone, string operation, Func<List<SObject>, bool, List<T>> run) where T : Database.SaveResult, new()
    {
        if (nested > 0 || !SecurityRuntime.HasRunAsUser || !records.Any(IsFile)) return run(records, allOrNone);
        if (FileViewer() is not { } viewer) return run(records, allOrNone);
        var remove = operation is "delete" or "undelete";
        T[] preset = null;
        for (var i = 0; i < records.Count; i++)
        {
            var id = records[i]?.Id;
            if (!IsFile(records[i]) || SecurityRuntime.Stored(id) is not { } stored || stored.ApiName is not ("ContentDocument" or "ContentVersion")) continue;
            if (CorpusApiRuntime.IsDeleted(id) != (operation == "undelete")) continue;
            if (viewer.File(stored) >= (remove ? ShareLevel.Delete : ShareLevel.Edit)) continue;
            var error = RecipesCompat.FileError(StatusCode.INSUFFICIENT_ACCESS_OR_READONLY, remove ? "insufficient access rights on object id" : FileDenied);
            if (allOrNone) throw TriggerDispatcher.DmlFailure(operation, i, id.ToString(), error);
            var failed = new T { success = false, id = id.ToString() };
            failed.errors.add(error);
            (preset ??= new T[records.Count])[i] = failed;
        }
        return preset == null ? run(records, allOrNone) : Wide11BCompat.Splice(records, preset, kept => run(kept, false));
    }

    private static bool IsFile(SObject r) => r?.Id != null && r.Id.to15() is var id && (id.StartsWith("069", StringComparison.Ordinal) || id.StartsWith("068", StringComparison.Ordinal));
}

public static partial class RecipesCompat
{
    internal static Database.Error FileError(string code, string message, string field = null)
    {
        var error = new Database.Error { statusCode = code, message = message };
        if (field != null) error.AddField(field);
        return error;
    }

    internal static bool ChecksFileRules(SObject r) => r?.ApiName is "ContentVersion" or "ContentDocument" or "ContentDocumentLink" or "ContentDistribution" or "ContentWorkspace";

    private static Database.Error Pick(SObject r, string field, string label, params string[] allowed) =>
        r.GetStoredField(field) is string { Length: > 0 } v && !allowed.Contains(v, StringComparer.OrdinalIgnoreCase)
            ? FileError(StatusCode.INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST, $"{label}: bad value for restricted picklist field: {v}", field) : null;

    private static bool Blank(SObject r, string f) => string.IsNullOrWhiteSpace(r.GetStoredField(f) as string);

    private static bool Gone(ID id) => CorpusApiRuntime.Stored(id) == null || CorpusApiRuntime.IsDeleted(id);

    internal static Database.Error CheckFileRules(SObject r, bool inserting)
    {
        if (!ChecksFileRules(r)) return null;
        if (inserting ? r.Id != null : r.Id == null || Gone(r.Id)) return null;
        var required = (string f) => FileError(StatusCode.REQUIRED_FIELD_MISSING, $"Required fields are missing: [{f}]", f);
        switch (r.ApiName)
        {
            case "ContentDistribution":
                return inserting && Blank(r, "Name") ? FileError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "A name must be specified.", "Name")
                    : inserting && Ref(r, "ContentVersionId") == null && Ref(r, "ContentDocumentId") == null ? FileError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "The content delivery must be related to a document.", "ContentVersionId") : null;
            case "ContentWorkspace":
                if (!inserting) return null;
                if (Blank(r, "Name")) return FileError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "Invalid name", "Name");
                var name = (string)r.GetStoredField("Name");
                return CorpusApiRuntime.All("ContentWorkspace").Any(w => string.Equals(w.GetStoredField("Name") as string, name, StringComparison.OrdinalIgnoreCase))
                    ? FileError(StatusCode.DUPLICATE_VALUE, "Another library already has this name. Enter a unique name.") : null;
            case "ContentDocumentLink":
                return CheckLink(r, inserting);
        }

        if ((Pick(r, "SharingPrivacy", "File Privacy on Records", "N", "P") ?? Pick(r, "SharingOption", "Prevent others from sharing and unsharing", "A", "R")) is { } bad) return bad;
        if (!inserting) return r.isSet("Title") && Blank(r, "Title") ? required("Title") : null;
        if (r.ApiName != "ContentVersion") return null;
        if (Pick(r, "Origin", "Content Origin", "C", "H") is { } origin) return origin;

        ID doc = Ref(r, "ContentDocumentId"), target = Ref(r, "FirstPublishLocationId");
        if (doc != null && doc.to15().StartsWith("069", StringComparison.Ordinal) && Gone(doc)) return FileError(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
        if (doc != null && target != null) return FileError(StatusCode.INVALID_ID_FIELD, "FirstPublishLocation can only be set for the first version of a document.", "FirstPublishLocationId");
        if (SharingRuntime.CheckFileInsert(r, doc, target) is { } denied) return denied;

        if (Ref(r, "ContentBodyId") != null || r.GetStoredField("ContentLocation") is "E" or "SFDC" || Ref(r, "ExternalDataSourceId") != null) return null;
        var path = !Blank(r, "PathOnClient");
        var url = !Blank(r, "ContentUrl");
        var data = r.GetStoredField("VersionData") is Blob b ? b.size() > 0 : r.GetStoredField("VersionData") is { } other && other.ToString() != "";
        if (path && url) return FileError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "One of these fields must be set: PathOnClient, ContentUrl.");
        if (url && data) return FileError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "You cannot set both of these fields: VersionData ContentUrl.");
        if (!path && !url) return FileError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "One of these fields must be set: PathOnClient, ContentUrl.");
        return path && !url && !data ? required("VersionData") : null;
    }

    private static Database.Error CheckLink(SObject r, bool inserting)
    {
        if ((Pick(r, "ShareType", "Share Type", "V", "C", "I") ?? Pick(r, "Visibility", "Visibility", "AllUsers", "InternalUsers", "SharedUsers")) is { } bad) return bad;
        var stored = inserting ? r : CorpusApiRuntime.Stored(r.Id);
        ID doc = Ref(stored, "ContentDocumentId"), target = Ref(stored, "LinkedEntityId");
        if (doc == null || target == null) return null;
        var prefix = target.to15()[..3];
        var share = (r.GetStoredField("ShareType") as string)?.ToUpperInvariant();
        if (inserting)
        {
            if (doc.to15().StartsWith("069", StringComparison.Ordinal) && Gone(doc)) return FileError(StatusCode.INVALID_CROSS_REFERENCE_KEY, "invalid cross reference id");
            if (prefix == "00G") return FileError(StatusCode.FIELD_INTEGRITY_EXCEPTION, "Linked Entity ID: id value of incorrect type: " + target, "LinkedEntityId");
            if (share == "I" && prefix is "005" or "00D") return FileError(StatusCode.INSUFFICIENT_ACCESS_OR_READONLY, "Invalid sharing type I", "ShareType");
            return null;
        }
        return share == "C" && prefix is not ("005" or "00D" or "0F9" or "058") && !string.Equals(stored.GetStoredField("ShareType") as string, "C", StringComparison.OrdinalIgnoreCase)
            ? FileError(StatusCode.INSUFFICIENT_ACCESS_OR_READONLY, "The sharing type cannot be updated because updates are not currently supported for the linked Entity type.", "ShareType") : null;
    }

    private static void AfterFileRules(SObject record, SObject stored, bool updating)
    {
        switch (stored.ApiName)
        {
            case "ContentWorkspaceMember" when !updating:
                if (Ref(stored, "MemberId") is { } who) Default(stored, "MemberType", IsUser(who) ? "U" : "G");
                break;
            case "ContentWorkspacePermission" when !updating:
                Default(stored, "Type", "Custom");
                foreach (var right in LibraryRights) Default(stored, "Permissions" + right, false);
                break;
            case "ContentWorkspace" when !updating:
                Default(stored, "IsRestrictContentTypes", false);
                Default(stored, "IsRestrictLinkedContentTypes", false);
                break;
            case "ContentDocumentLink" when !updating:
                if (stored.GetStoredField("ShareType") is string { Length: 1 } share) stored.PutInternal("ShareType", share.ToUpperInvariant());
                break;
            case "ContentDocument" when updating && record.isSet("OwnerId"):
                MoveOwner(stored.Id, Ref(stored, "OwnerId"));
                break;
            case "ContentVersion" when updating && record.isSet("OwnerId"):
                MoveOwner(Ref(stored, "ContentDocumentId"), Ref(stored, "OwnerId"));
                break;
        }
    }

    // The latest version and the owner's link move with the file's owner.
    private static void MoveOwner(ID docId, ID owner)
    {
        if (owner == null || CorpusApiRuntime.Stored(docId) is not { } doc) return;
        doc.PutInternal("OwnerId", owner);
        CorpusApiRuntime.Stored(Ref(doc, "LatestPublishedVersionId"))?.PutInternal("OwnerId", owner);
        var links = CorpusApiRuntime.All("ContentDocumentLink").Where(l => Ref(l, "ContentDocumentId") == docId).ToArray();
        var held = links.FirstOrDefault(l => IsUser(Ref(l, "LinkedEntityId")) && l.GetStoredField("ShareType") as string == "I");
        if (held == null || Ref(held, "LinkedEntityId") == owner) return;
        if (links.FirstOrDefault(l => Ref(l, "LinkedEntityId") == owner) is { } existing)
        {
            existing.PutInternal("ShareType", "I");
            LocalDatabase.RemoveHandler?.Invoke(held.Id);
        }
        else held.PutInternal("LinkedEntityId", owner);
    }
}

public static partial class Wide7BCompat
{
    // File objects have no Name column, even when their describe data is partial.
    private static void CheckFileName(string target, string select)
    {
        if (target is not ("ContentVersion" or "ContentDocument" or "ContentDocumentLink")) return;
        foreach (var item in SoqlCompat.Split(select)) CheckName(target, item.Trim());
    }
}
