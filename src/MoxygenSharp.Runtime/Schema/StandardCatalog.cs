using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Apex.System;

// Index over the embedded catalog of standard objects (third_party/salesforce-schema/catalog.txt).
// Shared by the runtime and the transpiler. Nothing is read until the first lookup,
// and each object is parsed on demand.
internal static class StandardCatalog
{
    internal sealed class Field
    {
        public string Name, Type, ReferenceTo, Relationship;
        public string[] Picklist;
        public bool Required, ReadOnly;

        public string ParentName => Relationship ?? (ReferenceTo == null ? null
            : Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) ? Name.Substring(0, Name.Length - 3) + "__r"
            : Name.Length > 2 && Name.EndsWith("Id", StringComparison.OrdinalIgnoreCase) ? Name.Substring(0, Name.Length - 2) : null);
    }

    internal sealed record Child(string Name, string Target, string Field, bool Cascade);

    internal sealed class Entry
    {
        public string Name, Prefix = "", Flags = "", Label, CustomSetting;
        public readonly List<Field> Fields = new();
        public readonly List<Child> Children = new();
        public bool Has(char flag) => Flags.IndexOf(flag) >= 0;
        public Field Find(string field) => Fields.FirstOrDefault(f => string.Equals(f.Name, field, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class Index
    {
        public string Text = "";
        public readonly Dictionary<string, int> At = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Picklists = new();
        public readonly Dictionary<string, Entry> Parsed = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Lazy<Index> Data = new(Load);

    private static Index Load()
    {
        var index = new Index();
        using var stream = typeof(StandardCatalog).Assembly.GetManifestResourceStream("StandardCatalog.txt");
        if (stream == null) return index;
        using var reader = new StreamReader(stream);
        var text = index.Text = reader.ReadToEnd();
        for (var i = 0; i < text.Length;)
        {
            var end = text.IndexOf('\n', i);
            if (end < 0) end = text.Length;
            if (end - i > 2 && text[i + 1] == '\t')
            {
                var tab = text.IndexOf('\t', i + 2);
                if (text[i] == 'O') index.At[text.Substring(i + 2, tab - i - 2)] = i;
                else if (text[i] == 'P') index.Picklists.Add(text.Substring(tab + 1, end - tab - 1));
            }
            i = end + 1;
        }
        return index;
    }

    public static int Count => Data.Value.At.Count;
    public static IEnumerable<string> Names => Data.Value.At.Keys;
    public static bool Contains(string name) => !string.IsNullOrEmpty(name) && Data.Value.At.ContainsKey(name);

    public static Entry Get(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var index = Data.Value;
        if (!index.At.TryGetValue(name, out var at)) return null;
        lock (index.Parsed)
        {
            if (index.Parsed.TryGetValue(name, out var hit)) return hit;
            var end = index.Text.IndexOf('\n', at);
            var cols = index.Text.Substring(at, (end < 0 ? index.Text.Length : end) - at).Split('\t');
            var entry = new Entry { Name = cols[1], Prefix = cols[2], Flags = cols[3] };
            foreach (var f in cols[4].Split(' ', StringSplitOptions.RemoveEmptyEntries)) entry.Fields.Add(ParseField(f, index));
            foreach (var c in cols[5].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = c.Split(':');
                entry.Children.Add(new Child(p[0], p[1], p[2].TrimEnd('!'), p[2].EndsWith('!')));
            }
            return index.Parsed[name] = entry;
        }
    }

    private static Field ParseField(string s, Index index)
    {
        var colon = s.IndexOf(':');
        var f = new Field { Name = s.Substring(0, colon), Type = TypeOf(s[colon + 1]) };
        var i = colon + 2;
        for (; i < s.Length && s[i] is '!' or '^'; i++)
        {
            if (s[i] == '!') f.Required = true; else f.ReadOnly = true;
        }
        if (i < s.Length && s[i] == '>') f.ReferenceTo = s.Substring(i + 1);
        else if (i < s.Length && s[i] == '#') f.Picklist = index.Picklists[int.Parse(s.AsSpan(i + 1))].Split('|');
        return f;
    }

    private static string TypeOf(char c) => c switch
    {
        'b' => "BOOLEAN", 'i' => "INTEGER", 'l' => "LONG", 'd' => "DOUBLE", 'c' => "CURRENCY", 'p' => "PERCENT",
        'D' => "DATE", 'T' => "DATETIME", 't' => "TIME", 'I' => "ID", 'r' => "REFERENCE", 'k' => "PICKLIST",
        'm' => "MULTIPICKLIST", 'a' => "TEXTAREA", 'h' => "PHONE", 'e' => "EMAIL", 'u' => "URL", 'B' => "BASE64",
        'y' => "ANYTYPE", 'A' => "ADDRESS", 'x' => "ENCRYPTEDSTRING", 'o' => "COMBOBOX", _ => "STRING"
    };

    // Share, History, Feed and ChangeEvent companions follow a fixed shape and are derived on demand.
    public static Entry Associated(string name, Func<string, Entry> parentOf)
    {
        if (name == null) return null;
        foreach (var kind in new[] { "ChangeEvent", "History", "Share", "Feed" })
        {
            if (name.Length <= kind.Length || !name.EndsWith(kind, StringComparison.OrdinalIgnoreCase)) continue;
            var parent = parentOf(name.Substring(0, name.Length - kind.Length));
            if (parent == null || parent.Has('e') || parent.Has('t')) return null;
            var e = new Entry { Name = parent.Name + kind, Flags = "q" };
            void Add(string n, string t, string r = null) => e.Fields.Add(new Field { Name = n, Type = t, ReferenceTo = r });
            switch (kind)
            {
                case "Share":
                    e.Prefix = "02c"; e.Flags = "cudq";
                    Add("ParentId", "REFERENCE", parent.Name); Add("UserOrGroupId", "REFERENCE", "Group,User");
                    Add("AccessLevel", "PICKLIST"); Add("RowCause", "PICKLIST");
                    break;
                case "History":
                    e.Prefix = "017";
                    Add(parent.Name + "Id", "REFERENCE", parent.Name); Add("Field", "PICKLIST"); Add("DataType", "PICKLIST");
                    Add("OldValue", "ANYTYPE"); Add("NewValue", "ANYTYPE");
                    break;
                case "Feed":
                    e.Prefix = "0D5";
                    Add("ParentId", "REFERENCE", parent.Name); Add("Type", "PICKLIST"); Add("Title", "STRING"); Add("Body", "TEXTAREA");
                    Add("LinkUrl", "URL"); Add("IsRichText", "BOOLEAN"); Add("RelatedRecordId", "ID"); Add("InsertedById", "REFERENCE", "User");
                    Add("CommentCount", "INTEGER"); Add("LikeCount", "INTEGER"); Add("BestCommentId", "ID");
                    break;
                default:
                    e.Flags = "e";
                    foreach (var f in parent.Fields) Add(f.Name, f.Type == "REFERENCE" ? "ID" : f.Type);
                    Add("ChangeEventHeader", "COMPLEXVALUE");
                    break;
            }
            return e;
        }
        return null;
    }
}
