using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class SoqlCompat
{
    private static readonly Regex IdBind = new(@"(?<![\w.:])(?<f>[A-Za-z_][\w.]*)\s*(?:=|!=|<>|\b(?:NOT\s+)?IN)\s*:\s*(?<b>\w+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DescOrder = new(@"^([A-Za-z_][\w.]*)\s+DESC(?:\s+NULLS\s+FIRST)?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static bool ShortId(object v) => v is string { Length: 15 } s && s.All(char.IsAsciiLetterOrDigit);

    private static bool HasShortId(object v) =>
        v is string ? ShortId(v) : v is global::System.Collections.IEnumerable items and not global::System.Collections.IDictionary && items.Cast<object>().Any(ShortId);

    // A 15-character string bound to an Id field matches the record with that Id.
    private static string WidenShortIds(string soql, Map<string, object> binds)
    {
        if (binds == null || binds.Count == 0 || !binds.Values.Any(HasShortId)) return soql;
        var n = 0;
        return WidenShortIds(soql, null, false, binds, ref n);
    }

    private static string WidenShortIds(string soql, string parent, bool child, Map<string, object> binds, ref int n)
    {
        var shape = Parse(soql);
        if (shape == null) return soql;
        var target = child ? Child(parent, shape.From)?.getChildSObject().ToString() : shape.From;
        if (target == null) return soql;
        var masked = DataCompatRuntime.Mask(soql);
        var inner = Subqueries(masked);
        var edits = new List<(int, int, string)>();
        foreach (var (start, end) in inner)
        {
            var body = soql.Substring(start + 1, end - start - 1);
            var wide = WidenShortIds(body, target, end <= shape.FromEnd, binds, ref n);
            if (wide != body) edits.Add((start + 1, end - start - 1, wide));
        }
        foreach (Match m in IdBind.Matches(masked, shape.FromEnd))
        {
            if (inner.Any(s => m.Index > s.Start && m.Index < s.End)) continue;
            var b = m.Groups["b"];
            if (!TryBind(binds, b.Value, out var value) || !HasShortId(value)) continue;
            if (Describe(target, m.Groups["f"].Value, out _)?.getType() is not (DisplayType.ID or DisplayType.REFERENCE)) continue;
            var name = "mxshortid" + n++;
            binds[name] = value is string one ? new ID(one).toString()
                : new List<object>(((global::System.Collections.IEnumerable)value).Cast<object>().Select(v => ShortId(v) ? new ID((string)v).toString() : v));
            edits.Add((b.Index, b.Length, name));
        }
        return Apply(soql, edits);
    }

    // Records sorted by a standard picklist in descending order put nulls last.
    private static string PicklistNulls(string soql, Shape shape, string target)
    {
        var body = shape.Get("ORDER BY");
        if (target == null || body == null || !body.Contains("desc", StringComparison.OrdinalIgnoreCase) || shape.Has("GROUP BY")) return soql;
        var items = Split(body);
        var changed = false;
        for (var i = 0; i < items.Count; i++)
        {
            var m = DescOrder.Match(items[i]);
            if (!m.Success || !OrgACompat.NullsLastDescending(Describe(target, m.Groups[1].Value, out _))) continue;
            items[i] = m.Groups[1].Value + " DESC NULLS LAST";
            changed = true;
        }
        if (!changed) return soql;
        var flat = Flat(DataCompatRuntime.Mask(soql));
        var at = Regex.Match(flat.Substring(shape.FromEnd), @"\bORDER\s+BY\s+", RegexOptions.IgnoreCase);
        if (!at.Success) return soql;
        var start = soql.IndexOf(body, shape.FromEnd + at.Index, StringComparison.Ordinal);
        return start < 0 ? soql : soql.Remove(start, body.Length).Insert(start, string.Join(", ", items));
    }
}

public static partial class SoqlFormat
{
    internal static object Aggregate(string fn, DescribeFieldResult field, object value)
    {
        if (value == null || !SoqlCompat.IsNumber(value)) return Format(value);
        var n = SoqlCompat.Number(value);
        if (fn is "sum" or "avg" or "min" or "max" && field?.getType() == DisplayType.CURRENCY)
            return (n < 0 ? "-" : "") + "$" + global::System.Math.Round(global::System.Math.Abs(n), MidpointRounding.AwayFromZero).ToString("#,##0", Us);
        return global::System.Math.Round(n, 3, MidpointRounding.AwayFromZero).ToString("#,##0.###", Us);
    }
}

// ORDER BY on a picklist follows the order of its defined values.
public static class Wide10BSort
{
    // Drops one view row without touching the record that owns its Id.
    public static Action<string, ID> RemoveView { get; set; }

    public static Dictionary<string, int> Ranks(string target, string field)
    {
        if (target == null || field == null || SoqlCompat.Field(target, field) is not { } f || f.getType() != DisplayType.PICKLIST) return null;
        var values = f.getPicklistValues();
        if (values == null || values.size() == 0) return null;
        var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in values) if (v.getValue() is { } text) ranks.TryAdd(text, ranks.Count);
        return ranks;
    }

    public static int Compare(Dictionary<string, int> ranks, string a, string b)
    {
        var x = ranks.TryGetValue(a, out var i) ? i : int.MaxValue;
        var y = ranks.TryGetValue(b, out var j) ? j : int.MaxValue;
        return x != y ? x.CompareTo(y) : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
    }
}

// Read-only child views assembled from activities, notes, attachments and files.
internal static partial class StandardRecordDefaults
{
    private static void PrepareViews(string soql)
    {
        if (Mentions(soql, "OpenActivities")) BuildView("OpenActivity", add => Activities(add, true));
        if (Mentions(soql, "ActivityHistories")) BuildView("ActivityHistory", add => Activities(add, false));
        if (Mentions(soql, "NotesAndAttachments")) BuildView("NoteAndAttachment", add => Papers(add, false));
        if (Mentions(soql, "CombinedAttachments")) BuildView("CombinedAttachment", add => { Papers(add, true); Files(add, "ParentId", false); });
        if (Mentions(soql, "AttachedContentDocuments")) BuildView("AttachedContentDocument", add => Files(add, "LinkedEntityId", false));
        if (Mentions(soql, "AttachedContentNotes")) BuildView("AttachedContentNote", add => Files(add, "LinkedEntityId", true));
    }

    private delegate SObject AddRow(ID id, SObject source);

    private static void BuildView(string type, Action<AddRow> fill)
    {
        if (!SchemaCatalog.Contains(type)) return;
        var stale = CorpusApiRuntime.All(type).ToDictionary(r => r.Id.to15());
        var fields = SoqlCompat.FieldsOf(type);
        fill((id, source) =>
        {
            var row = SchemaCatalog.NewSObject(type);
            foreach (var pair in source.FlatFields)
                if (pair.Value != null && fields.get(pair.Key) is { } f) row.PutInternal(f.getDescribe().getName(), pair.Value);
            row.Id = id;
            row.PutInternal("IsDeleted", false);
            stale.Remove(id.to15());
            LocalDatabase.StoreHandler(row);
            return row;
        });
        foreach (var old in stale.Values) Wide10BSort.RemoveView?.Invoke(type, old.Id);
    }

    private static void Activities(AddRow add, bool open)
    {
        foreach (var type in new[] { "Task", "Event" })
            foreach (var a in CorpusApiRuntime.All(type))
            {
                if (IsOpenActivity(a) != open) continue;
                var row = add(a.Id, a);
                var task = type == "Task";
                row.PutInternal("IsTask", task);
                row.PutInternal("IsClosed", task && On(a, "IsClosed"));
                foreach (var f in new[] { "IsAllDayEvent", "IsHighPriority", "IsReminderSet" }) row.PutInternal(f, On(a, f));
                Put(row, "ActivityType", a.GetStoredField("Type"));
                Put(row, "ActivitySubtype", a.GetStoredField(type + "Subtype"));
                Put(row, "PrimaryWhoId", a.GetStoredField("WhoId"));
            }
    }

    private static void Papers(AddRow add, bool combined)
    {
        foreach (var type in new[] { "Note", "Attachment" })
            foreach (var a in CorpusApiRuntime.All(type))
            {
                var row = add(a.Id, a);
                if (type == "Attachment") Put(row, "Title", a.GetStoredField("Name"));
                if (combined) { Put(row, "RecordType", type); Put(row, "ContentSize", a.GetStoredField("BodyLength")); }
                else { row.PutInternal("IsNote", type == "Note"); row.PutInternal("IsPrivate", On(a, "IsPrivate")); }
            }
    }

    private static void Files(AddRow add, string link, bool notesOnly)
    {
        foreach (var l in CorpusApiRuntime.All("ContentDocumentLink"))
        {
            if (Ref(l, "ContentDocumentId") is not { } doc) continue;
            if (notesOnly && Str(doc, "FileType") != "SNOTE") continue;
            var row = add(l.Id, doc);
            row.PutInternal(link, l.GetStoredField("LinkedEntityId"));
            if (link == "ParentId") Put(row, "RecordType", "File");
            else Put(row, "ContentDocumentId", doc.Id);
            if (notesOnly) Put(row, "TextPreview", RecipesCompat.PlainText(Ref(doc, "LatestPublishedVersionId")?.GetStoredField("VersionData") as Blob));
        }
    }
}
