using System.Net;
using System.Text.RegularExpressions;

namespace Apex.System;

// A ContentNote is a view of a ContentDocument whose versions hold .snote HTML.
// Both rows share one Id, and the ContentDocument row owns it.
public static partial class RecipesCompat
{
    private static readonly string[] NoteShared = { "Title", "OwnerId", "FileType", "FileExtension", "ContentSize", "ContentModifiedDate", "LatestPublishedVersionId", "SharingPrivacy", "CreatedById", "CreatedDate", "LastModifiedById", "LastModifiedDate", "SystemModstamp", "IsDeleted" };

    internal static bool IsNote(SObject r) => r?.ApiName == "ContentNote";

    private static SObject NoteRow(ID id) =>
        id == null || !SchemaCatalog.IsRegistered("ContentNote") ? null
            : LocalDatabase.AllHandler?.Invoke("ContentNote")?.FirstOrDefault(n => n?.Id != null && n.Id.to15() == id.to15());

    // The row a save wrote, which for a note is not the row its Id resolves to.
    internal static SObject SavedRow(SObject record, ID id, SObject stored) =>
        IsNote(record) && stored != null && !IsNote(stored) ? NoteRow(id) ?? stored : stored;

    internal static void SaveNote(SObject record, SObject note, bool updating)
    {
        if (!IsNote(note) || note.Id == null || LocalDatabase.StoreHandler == null) return;
        var title = note.GetStoredField("Title") as string ?? "Untitled Note";
        var body = note.GetStoredField("Content") as Blob;
        var doc = CorpusApiRuntime.Stored(note.Id);
        if (doc?.ApiName != "ContentDocument")
        {
            doc = SchemaCatalog.NewSObject("ContentDocument");
            doc.Id = note.Id;
            foreach (var f in new[] { "Title", "OwnerId", "SharingPrivacy", "CreatedById", "CreatedDate", "LastModifiedById", "LastModifiedDate", "SystemModstamp" })
                if (note.GetStoredField(f) is { } v) doc.PutInternal(f, v);
            doc.PutInternal("IsDeleted", false);
            var owner = Ref(doc, "OwnerId") ?? UserInfo.getUserId();
            doc.PutInternal("OwnerId", owner);
            doc.PutInternal("PublishStatus", "R");
            doc.PutInternal("IsArchived", false);
            doc.PutInternal("IsInternalOnly", false);
            Default(doc, "SharingPrivacy", "N");
            doc.PutInternal("SharingOption", "A");
            LocalDatabase.StoreHandler(doc);
            AddNoteVersion(doc, title, body);
            LinkFile(doc.Id, owner, "I");
        }
        else if (updating)
        {
            var version = CorpusApiRuntime.Stored(Ref(doc, "LatestPublishedVersionId"));
            var before = (version?.GetStoredField("VersionData") as Blob)?.bytes() ?? Array.Empty<byte>();
            if (record.isSet("Content") && !(body?.bytes() ?? Array.Empty<byte>()).SequenceEqual(before)) AddNoteVersion(doc, title, body);
            else
            {
                foreach (var f in new[] { "Title", "SharingPrivacy" })
                    if (record.isSet(f)) { doc.PutInternal(f, note.GetStoredField(f)); version?.PutInternal(f, note.GetStoredField(f)); }
            }
            if (record.isSet("OwnerId")) doc.PutInternal("OwnerId", note.GetStoredField("OwnerId"));
            foreach (var f in new[] { "LastModifiedById", "LastModifiedDate", "SystemModstamp" })
                if (note.GetStoredField(f) is { } v) doc.PutInternal(f, v);
        }
        FillNote(note, doc);
    }

    private static void AddNoteVersion(SObject doc, string title, Blob body)
    {
        var id = Insert("ContentVersion", ("Title", title), ("PathOnClient", title + ".snote"), ("VersionData", body), ("ContentDocumentId", doc.Id), ("OwnerId", Ref(doc, "OwnerId")));
        var version = CorpusApiRuntime.Stored(id);
        if (version == null) return;
        AfterSave(version, id);
        if (body == null) { version.PutInternal("ContentSize", 0); doc.PutInternal("ContentSize", 0); }
    }

    private static void FillNote(SObject note, SObject doc)
    {
        foreach (var f in NoteShared)
            if (doc.GetStoredField(f) is { } v) note.PutInternal(f, v);
        var version = CorpusApiRuntime.Stored(Ref(doc, "LatestPublishedVersionId"));
        var body = version?.GetStoredField("VersionData") as Blob;
        note.PutInternal("Content", body);
        note.PutInternal("TextPreview", PlainText(body));
        note.PutInternal("IsReadOnly", false);
        if (version?.GetStoredField("ContentBodyId") is { } content) note.PutInternal("LatestContentId", content);
    }

    // Keeps the note view in step with writes made through ContentDocument and ContentVersion.
    internal static void SyncNote(SObject stored)
    {
        var id = stored.ApiName switch { "ContentDocument" => stored.Id, "ContentVersion" => Ref(stored, "ContentDocumentId"), _ => null };
        if (id == null || !SchemaCatalog.IsRegistered("ContentNote")) return;
        if (CorpusApiRuntime.Stored(id) is not { ApiName: "ContentDocument" } doc || doc.GetStoredField("FileType") as string != "SNOTE") return;
        var note = NoteRow(id);
        if (note == null)
        {
            note = SchemaCatalog.NewSObject("ContentNote");
            note.Id = id;
            FillNote(note, doc);
            LocalDatabase.StoreHandler(note);
            return;
        }
        FillNote(note, doc);
    }

    internal static void PrepareNotes(string soql)
    {
        if (soql.IndexOf("ContentNote", StringComparison.OrdinalIgnoreCase) < 0 || !SchemaCatalog.IsRegistered("ContentNote")) return;
        foreach (var doc in CorpusApiRuntime.All("ContentDocument")) SyncNote(doc);
    }

    // Deleted flags are kept per row, so the twin of a deleted or restored document follows.
    internal static void SyncNoteDeletion()
    {
        if (!SchemaCatalog.IsRegistered("ContentNote") || LocalDatabase.AllHandler == null) return;
        foreach (var note in LocalDatabase.AllHandler("ContentNote").ToArray())
        {
            if (note?.Id == null) continue;
            var gone = CorpusApiRuntime.IsDeleted(note.Id);
            if (note.IsDeleted != gone) note.PutInternal("IsDeleted", gone);
            if (CorpusApiRuntime.Stored(note.Id) is { ApiName: "ContentDocument" } doc && doc.IsDeleted != gone) doc.PutInternal("IsDeleted", gone);
        }
    }

    internal static string PlainText(Blob body)
    {
        if (body == null) return null;
        var text = Wide10BCompat.Plain(Encoding.UTF8.GetString(body.bytes()));
        return text.Length == 0 ? null : text.Length > 255 ? text[..255] : text;
    }
}

internal static partial class Wide10BCompat
{
    private static readonly Regex Hidden = new(@"<(style|script|head)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Breaks = new(@"<br\s*/?>|</(p|div|li|tr|h[1-6])\s*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Tags = new(@"<[^>]*>", RegexOptions.Compiled);

    internal static string Plain(string html, bool paragraphs = false) =>
        html == null ? null : WebUtility.HtmlDecode(Tags.Replace(Breaks.Replace(Hidden.Replace(html, ""), m => paragraphs && m.Groups[1].Value.ToLowerInvariant() is "p" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" ? "\n\n" : "\n"), "")).Replace('\u00a0', ' ').Trim();
}
