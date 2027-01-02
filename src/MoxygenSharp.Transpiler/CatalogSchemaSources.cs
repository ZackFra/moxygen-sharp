using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Apex.System;
using Entry = Apex.System.StandardCatalog.Entry;
using Field = Apex.System.StandardCatalog.Field;

namespace MoxygenSharp.Transpiler;

// Per-project additions to the catalog: moxygen-schema.json and names found only in metadata.
internal static partial class CatalogSchemaSupport
{
    public const string SchemaFile = "moxygen-schema.json";
    [ThreadStatic] private static HashSet<string> fromFile;
    [ThreadStatic] private static List<string> metadataObjects;

    private static readonly HashSet<string> Types = new(("STRING BOOLEAN INTEGER DOUBLE DATE DATETIME TIME ID REFERENCE CURRENCY PERCENT PICKLIST MULTIPICKLIST "
        + "TEXTAREA PHONE EMAIL URL ENCRYPTEDSTRING DATACATEGORYGROUPREFERENCE BASE64 ANYTYPE COMPLEXVALUE ADDRESS LOCATION COMBOBOX JSON LONG").Split(' '));
    private static readonly HashSet<string> Common = new("Id OwnerId RecordTypeId CreatedDate CreatedById LastModifiedDate LastModifiedById SystemModstamp IsDeleted".Split(' '), IC);

    private static string NormalizeType(string t)
    {
        t = (t ?? "STRING").ToUpperInvariant();
        return t switch
        {
            "INT" => "INTEGER", "TEXT" => "STRING", "NUMBER" => "DOUBLE", "CHECKBOX" => "BOOLEAN", "LOOKUP" or "MASTERDETAIL" => "REFERENCE",
            "LONGTEXTAREA" or "HTML" => "TEXTAREA", "MULTISELECTPICKLIST" => "MULTIPICKLIST", "AUTONUMBER" => "STRING",
            _ => Types.Contains(t) ? t : "STRING"
        };
    }

    // A private copy of the catalog entry, so additions never leak into the shared catalog.
    private static Entry Overlay(string name)
    {
        if (project.Defined.TryGetValue(name, out var e)) return e;
        var src = StandardCatalog.Get(name);
        e = new Entry { Name = src?.Name ?? name, Prefix = src?.Prefix ?? "", Flags = (src?.Flags ?? "cudqo").Replace("n", "") };
        if (src != null) { e.Fields.AddRange(src.Fields); e.Children.AddRange(src.Children); }
        else if (!IsBuiltin(name) && !name.Contains("__")) e.Fields.Add(new Field { Name = "Name", Type = "STRING" });
        project.Defined[e.Name] = e;
        project.Resolved.Remove(e.Name);
        return e;
    }

    private static void Put(Entry e, Field f, bool replace)
    {
        var i = e.Fields.FindIndex(x => IC.Equals(x.Name, f.Name));
        if (i < 0) e.Fields.Add(f);
        else if (replace) e.Fields[i] = f;
    }

    // ---------- moxygen-schema.json ----------

    public static string FindSchemaFile(IEnumerable<string> roots)
    {
        var env = Environment.GetEnvironmentVariable("MOXYGEN_SCHEMA");
        if (!string.IsNullOrEmpty(env)) return File.Exists(env) ? env : throw new FileNotFoundException("MOXYGEN_SCHEMA points to a missing file: " + env);
        var list = roots.Where(Directory.Exists).Select(Path.GetFullPath).ToList();
        foreach (var r in list)
            if (File.Exists(Path.Combine(r, SchemaFile))) return Path.Combine(r, SchemaFile);
        // Walk up to the sfdx project root, and no further.
        var start = list.OrderBy(r => r.Length).FirstOrDefault();
        var chain = new List<string>();
        for (var d = start == null ? null : new DirectoryInfo(start); d != null && chain.Count < 8; d = d.Parent)
        {
            chain.Add(d.FullName);
            if (!File.Exists(Path.Combine(d.FullName, "sfdx-project.json"))) continue;
            return chain.Select(c => Path.Combine(c, SchemaFile)).FirstOrDefault(File.Exists);
        }
        return null;
    }

    private static string Str(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static bool? Bool(JsonElement e, string n) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(n, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
    private static string[] Strs(JsonElement e, string n)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(n, out var v)) return null;
        if (v.ValueKind == JsonValueKind.String) return v.GetString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : Str(x, "value")).Where(x => !string.IsNullOrEmpty(x)).ToArray() : null;
    }
    private static bool Ident_(string s) => s != null && ValidIdent.IsMatch(s);

    private static void LoadProjectFile(IReadOnlyList<string> roots)
    {
        fromFile = new HashSet<string>(IC);
        metadataObjects = new List<string>();
        var path = FindSchemaFile(roots);
        if (path == null) return;
        JsonDocument doc;
        try { doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); }
        catch (JsonException ex) { throw new InvalidDataException($"{path}: {ex.Message}"); }
        using (doc)
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("objects", out var objects) || objects.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"{path}: expected an \"objects\" map");
            var links = new List<(string Parent, StandardCatalog.Child Child)>();
            foreach (var o in objects.EnumerateObject())
            {
                if (!Ident_(o.Name) || o.Value.ValueKind != JsonValueKind.Object) throw new InvalidDataException($"{path}: invalid object \"{o.Name}\"");
                var custom = o.Name.Contains("__");
                var e = custom ? project.Custom[o.Name] = new Entry { Name = o.Name } : Overlay(o.Name);
                if (!custom) fromFile.Add(e.Name);
                var fresh = !custom && !StandardCatalog.Contains(o.Name);
                if (fresh) e.Fields.Clear();
                if (Str(o.Value, "keyPrefix") is { Length: 3 } prefix) e.Prefix = prefix;
                e.Label = Str(o.Value, "label");
                e.CustomSetting = Str(o.Value, "customSetting");
                var flags = "";
                foreach (var (key, ch, def) in new[] { ("createable", 'c', true), ("updateable", 'u', true), ("deletable", 'd', true), ("queryable", 'q', true), ("searchable", 's', false) })
                    if (Bool(o.Value, key) ?? (fresh ? def : e.Has(ch))) flags += ch;
                var owned = false;
                if (o.Value.TryGetProperty("fields", out var fields) && fields.ValueKind == JsonValueKind.Object)
                {
                    foreach (var f in fields.EnumerateObject())
                    {
                        if (!Ident_(f.Name)) throw new InvalidDataException($"{path}: invalid field \"{o.Name}.{f.Name}\"");
                        if (IC.Equals(f.Name, "OwnerId")) { owned = true; flags += 'o'; }
                        if (IC.Equals(f.Name, "RecordTypeId")) flags += 'r';
                        if (IC.Equals(f.Name, "ReplayId") && !custom) flags += 'e';
                        if (Common.Contains(f.Name)) continue;
                        var type = NormalizeType(f.Value.ValueKind == JsonValueKind.String ? f.Value.GetString() : Str(f.Value, "type"));
                        var refs = (Strs(f.Value, "referenceTo") ?? Array.Empty<string>()).Where(Ident_).ToArray();
                        if (refs.Length > 0 && type == "STRING" && Str(f.Value, "type") == null) type = "REFERENCE";
                        if (type == "REFERENCE" && refs.Length == 0) type = "ID";
                        var rel = Str(f.Value, "relationshipName");
                        var pick = Strs(f.Value, "picklistValues");
                        var field = new Field
                        {
                            Name = f.Name, Type = type, ReferenceTo = type == "REFERENCE" ? string.Join(",", refs) : null,
                            Relationship = type == "REFERENCE" && Ident_(rel) ? rel : null,
                            Picklist = pick is { Length: > 0 } ? pick : e.Find(f.Name)?.Picklist,
                            Required = Bool(f.Value, "nillable") == false, ReadOnly = Bool(f.Value, "calculated") == true
                        };
                        Put(e, field, true);
                    }
                }
                if (fresh && !owned && !flags.Contains('e') && Bool(o.Value, "hasOwner") != false && !o.Value.TryGetProperty("createable", out _)) flags += 'o';
                if (Bool(o.Value, "hasOwner") == true && !flags.Contains('o')) flags += 'o';
                e.Flags = flags;
                if (o.Value.TryGetProperty("childRelationships", out var kids) && kids.ValueKind == JsonValueKind.Array)
                {
                    foreach (var k in kids.EnumerateArray())
                    {
                        var c = new StandardCatalog.Child(Str(k, "relationshipName"), Str(k, "childSObject"), Str(k, "field"), Bool(k, "cascadeDelete") == true);
                        if (!Ident_(c.Name) || !Ident_(c.Target) || !Ident_(c.Field)) continue;
                        links.Add((e.Name, c));
                        if (custom) continue;
                        e.Children.RemoveAll(x => IC.Equals(x.Name, c.Name));
                        e.Children.Add(c);
                    }
                }
            }
            // Custom fields carry their child relationship name on the lookup itself.
            foreach (var (parent, c) in links)
                if (c.Name.EndsWith("__r", StringComparison.OrdinalIgnoreCase) && (project.Custom.GetValueOrDefault(c.Target) ?? project.Defined.GetValueOrDefault(c.Target))?.Find(c.Field) is { } f && f.ReferenceTo == parent)
                    childNames[(c.Target + "." + f.Name).ToLowerInvariant()] = c.Name[..^3];
        }
    }

    [ThreadStatic] private static Dictionary<string, string> childNamesStore;
    private static Dictionary<string, string> childNames => childNamesStore ??= new();

    private static string MetadataType(string t) => t switch
    {
        "BOOLEAN" => "Checkbox", "INTEGER" or "LONG" or "DOUBLE" => "Number", "CURRENCY" => "Currency", "PERCENT" => "Percent",
        "DATE" => "Date", "DATETIME" => "DateTime", "TIME" => "Time", "REFERENCE" => "Lookup", "EMAIL" => "Email", "PHONE" => "Phone",
        "URL" => "Url", "PICKLIST" => "Picklist", "MULTIPICKLIST" => "MultiselectPicklist", "TEXTAREA" => "TextArea", _ => "Text"
    };

    private static CustomField ToCustom(Entry e, Field f) => new()
    {
        Name = f.Name, Type = MetadataType(f.Type), ReferenceTo = f.ReferenceTo, PicklistValues = f.Picklist,
        RelationshipName = childNames.GetValueOrDefault((e.Name + "." + f.Name).ToLowerInvariant())
    };

    // Managed-package and other custom objects in the schema file join the project's custom objects.
    public static void MergeCustom(Dictionary<string, CustomObject> objects, Dictionary<string, CustomObject> standard)
    {
        if (project == null) return;
        void Merge(Dictionary<string, CustomObject> into, Entry e)
        {
            var fields = e.Fields.Where(f => f.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || f.Name.EndsWith("__pc", StringComparison.OrdinalIgnoreCase)).ToList();
            if (into == standard && fields.Count == 0) return;
            if (!into.TryGetValue(e.Name, out var c)) into[e.Name] = c = new CustomObject { Name = e.Name };
            c.CustomSettingsType ??= e.CustomSetting;
            foreach (var f in fields)
                if (c.Fields.All(x => !IC.Equals(x.Name, f.Name))) c.Fields.Add(ToCustom(e, f));
        }
        if (objects != null) foreach (var e in project.Custom.Values) Merge(objects, e);
        if (standard != null) foreach (var e in project.Defined.Values) if (fromFile.Contains(e.Name)) Merge(standard, e);
    }

    // ---------- metadata ----------

    private static readonly Regex StdName = new(@"^[A-Z][A-Za-z0-9]{2,60}$", RegexOptions.Compiled);
    private static readonly Regex PermObject = new(@"<object>\s*([A-Za-z0-9]+)\s*</object>", RegexOptions.Compiled);
    private static readonly Regex PermField = new(@"<field>\s*([A-Za-z0-9]+)\.([A-Za-z0-9]+)\s*</field>", RegexOptions.Compiled);
    private static readonly Regex PermRecordType = new(@"<recordType>\s*([A-Za-z0-9]+)\.", RegexOptions.Compiled);
    private static readonly HashSet<string> NotObjects = new("Activity PersonAccount BusinessAccount LookedUpFromActivity".Split(' '), IC);

    private static IEnumerable<string> Owners(string name)
    {
        if (!StdName.IsMatch(name ?? "")) yield break;
        if (name == "Activity") { yield return "Task"; yield return "Event"; yield break; }
        if (name is "PersonAccount" or "BusinessAccount") { yield return "Account"; yield break; }
        if (!NotObjects.Contains(name)) yield return name;
    }

    private static void InferObject(string name)
    {
        foreach (var o in Owners(name))
        {
            if (IsBuiltin(o)) continue;
            if (Lookup(o) == null) Overlay(o);
            metadataObjects.Add(o);
        }
    }

    private static void InferField(string owner, string field, string type = null, string refs = null, string[] pick = null)
    {
        if (!StdName.IsMatch(field ?? "") || Common.Contains(field)) return;
        foreach (var o in Owners(owner))
        {
            var v = View.Value;
            if (v.Base.Contains(field) && !IC.Equals(field, "Name")) continue;
            if (v.Objects.TryGetValue(o, out var have) && (have.ContainsKey(field) || v.Schema.GetValueOrDefault(o)?.Contains(field) == true)) continue;
            if (Lookup(o) is { } known && (known.Find(field) != null || known.Fields.Any(f => IC.Equals(f.ParentName, field)))) continue;
            if (IsBuiltin(o) && o is "Name" or "AggregateResult") continue;
            var e = Overlay(o);
            var f = new Field { Name = field, Type = type ?? GuessType(field), Picklist = pick };
            if (refs != null) { f.Type = "REFERENCE"; f.ReferenceTo = refs; }
            else if (f.Type == "REFERENCE")
            {
                var target = field.EndsWith("Id") ? field[..^2] : null;
                if (target != null && (IsBuiltin(target) || StandardCatalog.Contains(target))) f.ReferenceTo = IsBuiltin(target) ? v.ApiOf[v.ClrOf[target]] : StandardCatalog.Get(target).Name;
                else f.Type = "ID";
            }
            Put(e, f, true);
        }
    }

    private static string GuessType(string f) =>
        Regex.IsMatch(f, "^(Is|Has|Can|Should|Allow|Enable)[A-Z]") ? "BOOLEAN"
        : f.EndsWith("DateTime") || f is "LastViewedDate" or "LastReferencedDate" ? "DATETIME"
        : f.EndsWith("Date") ? "DATE"
        : f.EndsWith("Id") ? "REFERENCE"
        : Regex.IsMatch(f, "(Amount|Price|Revenue|Cost)$") ? "CURRENCY"
        : Regex.IsMatch(f, "(Count|Quantity)$|^NumberOf") ? "DOUBLE"
        : f.EndsWith("Percent") ? "PERCENT" : "STRING";

    private static XElement Xml(string file)
    {
        try { return MetadataXml.Load(file).Root; }
        catch (System.Xml.XmlException) { return null; }
    }
    private static string X(XElement e, string n) => e?.Elements().FirstOrDefault(c => c.Name.LocalName == n)?.Value.Trim();

    private static void InferFieldXml(string owner, XElement x, string fallback)
    {
        var name = X(x, "fullName") ?? fallback;
        var type = X(x, "type");
        var refs = string.Join(",", x.Elements().Where(c => c.Name.LocalName == "referenceTo").Select(c => c.Value.Trim()).Where(Ident_));
        var pick = x.Descendants().Where(c => c.Name.LocalName is "value" or "picklistValues").Select(c => X(c, "fullName")).Where(s => !string.IsNullOrEmpty(s)).ToArray();
        InferField(owner, name, type == null ? (pick.Length > 0 ? "PICKLIST" : null) : NormalizeType(type), refs.Length > 0 ? refs : null, pick.Length > 0 ? pick : null);
    }

    private static bool Ends(string s, string suffix) => s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);

    private static void LoadMetadata(IReadOnlyList<string> roots)
    {
        var seen = new HashSet<string>();
        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetFileName(file);
                if (Ends(name, ".cls") || Ends(name, ".cls-meta.xml") || Ends(name, ".trigger") || Ends(name, ".js")) continue;
                var isPerm = Ends(name, ".permissionset-meta.xml") || Ends(name, ".permissionset") || Ends(name, ".profile-meta.xml") || Ends(name, ".profile") || Ends(name, ".mutingpermissionset-meta.xml");
                var isField = Ends(name, ".field-meta.xml");
                var isObject = Ends(name, ".object-meta.xml") || Ends(name, ".object");
                var isOther = Ends(name, ".recordType-meta.xml") || Ends(name, ".validationRule-meta.xml") || Ends(name, ".fieldSet-meta.xml") || Ends(name, ".listView-meta.xml") || Ends(name, ".compactLayout-meta.xml");
                if (!(isPerm || isField || isObject || isOther) || !seen.Add(Path.GetFullPath(file))) continue;
                var stem = name.Substring(0, name.IndexOf('.'));
                var dir = Path.GetDirectoryName(file);

                if (isPerm)
                {
                    var text = File.ReadAllText(file);
                    foreach (Match m in PermObject.Matches(text)) InferObject(m.Groups[1].Value);
                    foreach (Match m in PermRecordType.Matches(text)) InferObject(m.Groups[1].Value);
                    foreach (Match m in PermField.Matches(text)) { InferObject(m.Groups[1].Value); InferField(m.Groups[1].Value, m.Groups[2].Value); }
                }
                else if (isObject)
                {
                    if (!StdName.IsMatch(stem)) continue;
                    InferObject(stem);
                    if (Ends(name, ".object") && Xml(file) is { } x)
                        foreach (var f in x.Elements().Where(c => c.Name.LocalName == "fields")) InferFieldXml(stem, f, null);
                }
                else
                {
                    var ownerDir = Path.GetDirectoryName(dir);
                    if (ownerDir == null || !IC.Equals(Path.GetFileName(Path.GetDirectoryName(ownerDir)), "objects")) continue;
                    var owner = Path.GetFileName(ownerDir);
                    if (!StdName.IsMatch(owner)) continue;
                    InferObject(owner);
                    if (isField && StdName.IsMatch(stem) && Xml(file) is { } x) InferFieldXml(owner, x, stem);
                    else if (Ends(name, ".fieldSet-meta.xml") && Xml(file) is { } fs)
                        foreach (var f in fs.Descendants().Where(c => c.Name.LocalName == "field")) InferField(owner, f.Value.Trim());
                    else if (Ends(name, ".recordType-meta.xml") && Xml(file) is { } rt)
                        foreach (var f in rt.Descendants().Where(c => c.Name.LocalName == "picklist")) InferField(owner, f.Value.Trim(), Lookup(Owners(owner).FirstOrDefault())?.Find(f.Value.Trim()) == null ? "PICKLIST" : null);
                }
            }
        }
        metadataObjects = metadataObjects.Distinct(IC).ToList();
    }
}
