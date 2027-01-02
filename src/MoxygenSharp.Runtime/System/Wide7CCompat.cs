namespace Apex.System
{
    // Platform behavior of Salesforce Files.
    public static partial class RecipesCompat
    {
        private static ID Ref(SObject r, string f) => DataCompatRuntime.AsId(r?.GetStoredField(f));
        private static void Default(SObject r, string f, object v) { if (v != null && r.GetStoredField(f) == null) r.PutInternal(f, v); }
        private static bool IsUser(ID id) => id != null && id.to15().StartsWith("005");

        private static SObject LinkOf(ID doc, ID target) =>
            CorpusApiRuntime.All("ContentDocumentLink").FirstOrDefault(l => Ref(l, "ContentDocumentId") == doc && Ref(l, "LinkedEntityId") == target && !CorpusApiRuntime.IsDeleted(l.Id));

        internal static bool ChecksFiles(SObject r) => r?.ApiName is "ContentVersion" or "ContentDocumentLink";

        internal static Database.Error CheckFile(SObject r, bool inserting)
        {
            if (!inserting || !ChecksFiles(r) || r.Id != null) return null;
            if (r.ApiName == "ContentDocumentLink")
            {
                ID doc = Ref(r, "ContentDocumentId"), target = Ref(r, "LinkedEntityId");
                if (doc == null || target == null)
                {
                    var missing = new List<string>();
                    if (doc == null) missing.add("ContentDocumentId");
                    if (target == null) missing.add("LinkedEntityId");
                    var error = new Database.Error { statusCode = StatusCode.REQUIRED_FIELD_MISSING, message = "Required fields are missing: [" + string.Join(", ", missing) + "]" };
                    foreach (var name in missing) error.AddField(name);
                    return error;
                }
                return doc != null && target != null && LinkOf(doc, target) != null
                    ? new Database.Error { statusCode = StatusCode.DUPLICATE_VALUE, message = $"Document with ID: {doc.to15()} is already linked with the entity with ID: {target.to15()}" }
                    : null;
            }
            return Ref(r, "ContentBodyId") is { } body && CorpusApiRuntime.All("ContentVersion").Any(v => Ref(v, "ContentBodyId") == body)
                ? new Database.Error { statusCode = StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, message = "The specified content bodies aren't available or can't be used to create files." }
                : null;
        }

        private static void PrepareVersion(SObject v, ID id, ref string type, ref int? size)
        {
            var doc = CorpusApiRuntime.Stored(Ref(v, "ContentDocumentId"));
            if (v.GetStoredField("Title") == null)
            {
                var title = doc?.GetStoredField("Title") as string;
                if (title == null && v.GetStoredField("PathOnClient") is string { Length: > 0 } path)
                {
                    title = path[(path.LastIndexOfAny(new[] { '/', '\\' }) + 1)..];
                    var dot = title.LastIndexOf('.');
                    if (dot > 0) title = title[..dot];
                }
                Default(v, "Title", title);
            }
            if (v.GetStoredField("VersionData") is Blob data)
            {
                Default(v, "ContentBodyId", ID.valueOf("05T" + id.to15()[3..]));
                v.PutInternal("Checksum", Convert.ToHexString(global::System.Security.Cryptography.MD5.HashData(data.bytes())).ToLowerInvariant());
            }
            else if (v.GetStoredField("ContentUrl") != null) { type = "LINK"; size ??= 0; }
            Default(v, "OwnerId", Ref(doc, "OwnerId") ?? UserInfo.getUserId());
            Default(v, "ContentModifiedById", UserInfo.getUserId());
            Default(v, "Origin", "C");
            Default(v, "ContentLocation", "S");
            Default(v, "IsMajorVersion", true);
            Default(v, "IsAssetEnabled", false);
            Default(v, "SharingPrivacy", doc?.GetStoredField("SharingPrivacy") ?? "N");
            Default(v, "SharingOption", doc?.GetStoredField("SharingOption") ?? "A");
            foreach (var f in new[] { "NegativeRatingCount", "PositiveRatingCount", "RatingCount" }) Default(v, f, 0);
        }

        private static void PublishVersion(SObject v, ID docId, ID target, bool first)
        {
            var doc = CorpusApiRuntime.Stored(docId);
            if (doc == null) return;
            if (first)
            {
                var owner = Ref(v, "OwnerId") ?? UserInfo.getUserId();
                doc.PutInternal("OwnerId", owner);
                Default(v, "FirstPublishLocationId", owner);
                doc.PutInternal("PublishStatus", "R");
                doc.PutInternal("IsArchived", false);
                doc.PutInternal("IsInternalOnly", false);
                foreach (var f in new[] { "SharingPrivacy", "SharingOption", "Description" }) Default(doc, f, v.GetStoredField(f));
                if (target != null && target != owner) LinkFile(docId, target);
                LinkFile(docId, owner, "I");
            }
            else if (v.GetStoredField("Description") is { } text) doc.PutInternal("Description", text);
            v.PutInternal("PublishStatus", doc.GetStoredField("PublishStatus") ?? "R");
        }

        private static void LinkFile(ID doc, ID target, string share = "V")
        {
            if (doc == null || target == null || LinkOf(doc, target) != null) return;
            if (CorpusApiRuntime.Stored(Insert("ContentDocumentLink", ("ContentDocumentId", doc), ("LinkedEntityId", target), ("ShareType", share), ("Visibility", "AllUsers"))) is { } link)
            {
                FileInLibrary(link);
                ShareFile(link);
            }
        }

        // Sharing a private file with a record publishes it.
        private static void ShareFile(SObject link)
        {
            ID docId = Ref(link, "ContentDocumentId"), target = Ref(link, "LinkedEntityId");
            var doc = CorpusApiRuntime.Stored(docId);
            if (doc == null || target == null || target == Ref(doc, "OwnerId") || doc.GetStoredField("PublishStatus") as string != "R") return;
            doc.PutInternal("PublishStatus", "P");
            foreach (var v in CorpusApiRuntime.All("ContentVersion"))
                if (Ref(v, "ContentDocumentId") == docId) v.PutInternal("PublishStatus", "P");
        }

        private static void AttachToFeed(SObject feed, ID version)
        {
            if (feed == null || version == null || !version.to15().StartsWith("068")) return;
            feed.PutInternal("Type", "ContentPost");
            feed.PutInternal("HasContent", true);
            Default(feed, "RelatedRecordId", version);
            var parent = Ref(feed, "ParentId");
            if (parent != null) LinkFile(Ref(CorpusApiRuntime.Stored(version), "ContentDocumentId"), parent);
        }

        internal static void AfterFileSave(SObject record, SObject stored, bool updating)
        {
            AfterFileRules(record, stored, updating);
            switch (stored.ApiName)
            {
                case "ContentNote":
                    SaveNote(record, stored, updating);
                    break;
                case "ContentVersion" when updating && GeneratedFieldAccess.Flag(stored.GetStoredField("IsLatest")) == true:
                    Mirror(record, stored, CorpusApiRuntime.Stored(Ref(stored, "ContentDocumentId")));
                    break;
                case "ContentDocument" when updating:
                    Mirror(record, stored, CorpusApiRuntime.Stored(Ref(stored, "LatestPublishedVersionId")));
                    break;
                case "ContentDocumentLink" when !updating:
                    ShareFile(stored);
                    break;
                case "ContentWorkspaceDoc" when !updating:
                    AddToLibrary(stored);
                    break;
                case "FeedItem" when !updating:
                    Default(stored, "HasContent", false);
                    Default(stored, "Type", stored.GetStoredField("LinkUrl") != null ? "LinkPost" : "TextPost");
                    AttachToFeed(stored, Ref(stored, "RelatedRecordId"));
                    break;
                case "FeedAttachment" when !updating:
                    AttachToFeed(CorpusApiRuntime.Stored(Ref(stored, "FeedEntityId")), Ref(stored, "RecordId"));
                    break;
                case "QuoteDocument" when !updating && stored.GetStoredField("ContentVersionDocumentId") == null:
                {
                    var quote = Ref(stored, "QuoteId");
                    var n = CorpusApiRuntime.All("QuoteDocument").Count(q => Ref(q, "QuoteId") == quote);
                    var name = stored.GetStoredField("Name") as string ?? $"{CorpusApiRuntime.Stored(quote)?.GetStoredField("Name")}_V{n}.pdf";
                    stored.PutInternal("Name", name);
                    var title = name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
                    var body = stored.GetStoredField("Document") as Blob ?? Blob.valueOf("%PDF-1.4\n%%EOF\n");
                    var version = Insert("ContentVersion", ("Title", title), ("PathOnClient", title + ".pdf"), ("VersionData", body), ("FirstPublishLocationId", quote));
                    AfterSave(CorpusApiRuntime.Stored(version), version);
                    stored.PutInternal("ContentVersionDocumentId", version);
                    break;
                }
            }
        }

        private static void Mirror(SObject record, SObject from, SObject to)
        {
            if (to == null) return;
            foreach (var f in new[] { "Title", "Description", "SharingOption", "SharingPrivacy" })
                if (record.isSet(f)) to.PutInternal(f, from.GetStoredField(f));
        }
    }
}

namespace Apex.System
{
    internal static class Wide7CCompat
    {
        // Quote lines share their field descriptions with opportunity lines.
        internal static string DescribeTwin(string o, string f) => o == "QuoteLineItem" && f is "Product2Id" or "PricebookEntryId" or "UnitPrice" or "ListPrice" or "TotalPrice" or "Subtotal" or "Quantity" or "Discount" or "ServiceDate" or "SortOrder" ? "OpportunityLineItem" : null;
        internal static bool DerivedLineField(string o, string f) => o is "QuoteLineItem" or "Quote" && f is "Subtotal" or "TotalPrice" or "GrandTotal" or "LineItemCount" or "LineNumber" || o == "QuoteLineItem" && f is "ListPrice" or "Product2Id";

        // Datetime.now() keeps whole seconds here, while the org's millisecond clock moves on between inserts.
        private static bool ClockStamped(string name)
        {
            var now = Datetime.now().getTime();
            foreach (global::System.Text.RegularExpressions.Match m in global::System.Text.RegularExpressions.Regex.Matches(name, @"(?<!\d)\d{13}(?!\d)"))
                if (long.Parse(m.Value) is var stamp && (stamp % 1000 == 0 || Wide11CClock.Issued(stamp)) && global::System.Math.Abs(stamp - now) < 3_600_000) return true;
            return false;
        }

        internal static Database.Error CheckUser(SObject r, bool inserting)
        {
            if (FieldConstraints.InvalidStandardEmail(r, inserting) is { } bad) return bad;
            if (!inserting || r.GetStoredField("Username") is not string { Length: > 0 } name) return null;
            if (ClockStamped(name)) return null;
            return CorpusApiRuntime.All("User").Any(u => string.Equals(u.GetStoredField("Username") as string, name, StringComparison.OrdinalIgnoreCase))
                ? new Database.Error { statusCode = StatusCode.DUPLICATE_USERNAME, message = "Duplicate Username.<br>The username already exists in this or another Salesforce organization. Usernames must be unique across all Salesforce organizations. To resolve, use a different username (it doesn't need to match the user's email address). " }
                : null;
        }
    }
}
