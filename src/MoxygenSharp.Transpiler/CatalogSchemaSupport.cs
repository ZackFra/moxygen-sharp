using System.Text;
using System.Text.RegularExpressions;
using Apex.System;
using Entry = Apex.System.StandardCatalog.Entry;
using Field = Apex.System.StandardCatalog.Field;

namespace MoxygenSharp.Transpiler;

// Generates C# for the catalog objects one project references. Everything else in the
// catalog is left to the runtime, which registers it on first lookup.
internal static partial class CatalogSchemaSupport
{
    private static readonly StringComparer IC = StringComparer.OrdinalIgnoreCase;
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    public const string FileName = "MoxygenCatalogObjects.cs";

    internal sealed record Member(string Name, string Clr, StandardMemberKind Kind, string Key, string Target, string Type);

    internal sealed class Obj
    {
        public Entry Entry;
        public string Name, Clr;
        public bool Builtin, Defined;
        public readonly Dictionary<string, Member> Members = new(IC);
        // A field named like its object cannot be a C# member of that class.
        public Member SelfNamed;
        public readonly List<string> ExtraFields = new();
        public readonly List<StandardCatalog.Child> ExtraChildren = new();
    }

    // ---------- what the runtime assembly already declares ----------

    private sealed class RuntimeView
    {
        public readonly Dictionary<string, Dictionary<string, string>> Objects = new(IC); // api name -> member -> clr type
        public readonly Dictionary<string, string> ClrOf = new(IC);
        public readonly Dictionary<string, string> ApiOf = new(IC);
        public readonly HashSet<string> Taken = new(IC);
        public readonly HashSet<string> StaticOnly = new(IC);
        public readonly HashSet<string> Base = new(IC);
        public readonly Dictionary<string, HashSet<string>> Schema = new(IC);
    }

    private static readonly Lazy<RuntimeView> View = new(LoadView);

    private static IEnumerable<(string Name, string Text)> Resources()
    {
        var asm = typeof(CatalogSchemaSupport).Assembly;
        foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith("RtSrc.") || n == "SchemaCatalog.source"))
        {
            using var reader = new StreamReader(asm.GetManifestResourceStream(res));
            yield return (res.Replace('\\', '/'), reader.ReadToEnd());
        }
    }

    private static readonly Regex MemberRx = new(@"\b(?:public|internal|protected)\s+((?:(?:static|virtual|override|new|readonly|const|abstract|sealed)\s+)*)([\w.<>?,\[\]:]+(?:\s*,\s*[\w.<>?]+>?)?)\s+@?(\w+)\s*(?:<[\w, ]+>)?\s*(\(|=|;|\{)");
    private static readonly Regex TypeRx = new(@"(?m)^([ \t]*)(?:\[[^\]\n]*\]\s*)*(?:public|internal)\s+((?:\w+\s+)*?)(?:class|interface|enum|struct|record)\s+(?:struct\s+|class\s+)?(\w+)([^{;\n]*)");

    private static RuntimeView LoadView()
    {
        var v = new RuntimeView();
        var notStatic = new HashSet<string>(IC);
        var classes = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var api = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (res, text) in Resources())
        {
            if (res == "SchemaCatalog.source" || res.StartsWith("RtSrc.Schema/"))
            {
                foreach (Match m in Regex.Matches(text, @"Field\(""(\w+)"", ""(\w+)"""))
                {
                    if (!v.Schema.TryGetValue(m.Groups[1].Value, out var set)) v.Schema[m.Groups[1].Value] = set = new(IC);
                    set.Add(m.Groups[2].Value);
                }
            }
            var soql = text.IndexOf("namespace Apex.SObjects", StringComparison.Ordinal);
            var split = soql < 0 ? 0 : text.IndexOf("\nnamespace ", soql + 5);
            if (soql >= 0 && split < 0) split = text.Length;
            var records = text.Substring(0, split);
            var rest = text.Substring(split);

            foreach (Match m in TypeRx.Matches(rest))
            {
                if (m.Groups[1].Length > 0 && !Regex.IsMatch(rest, @"^namespace [\w.]+\s*\{", RegexOptions.Multiline)) continue;
                if (m.Groups[1].Length > 4) continue;
                v.Taken.Add(m.Groups[3].Value);
                if (!m.Groups[2].Value.Contains("static")) notStatic.Add(m.Groups[3].Value);
            }

            foreach (Match m in Regex.Matches(rest, @"class SObject\s*\{"))
            {
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(SourceScanner.Mask(rest, true), open);
                if (close < 0) continue;
                foreach (Match x in MemberRx.Matches(rest.Substring(open, close - open))) v.Base.Add(x.Groups[3].Value);
            }

            var heads = Regex.Matches(records, @"class (\w+)(\s*:\s*SObject)?").Cast<Match>().ToList();
            for (var i = 0; i < heads.Count; i++)
            {
                var name = heads[i].Groups[1].Value;
                var end = i + 1 < heads.Count ? heads[i + 1].Index : records.Length;
                var body = records.Substring(heads[i].Index, end - heads[i].Index);
                if (heads[i].Groups[2].Success)
                {
                    var b = Regex.Match(body, @"base\(""(\w+)""\)");
                    api[name] = b.Success ? b.Groups[1].Value : name;
                }
                if (!classes.TryGetValue(name, out var map)) classes[name] = map = new(IC);
                foreach (Match x in MemberRx.Matches(body))
                    if (x.Groups[2].Value is not ("class" or "partial")) map.TryAdd(x.Groups[3].Value, x.Groups[2].Value);
            }
        }
        foreach (var (clr, name) in api)
        {
            v.Objects[name] = classes[clr];
            v.ClrOf[name] = clr;
            v.ApiOf[clr] = name;
            v.Taken.Add(clr);
        }
        foreach (var n in v.Taken) if (!notStatic.Contains(n) && !v.ApiOf.ContainsKey(n)) v.StaticOnly.Add(n);
        foreach (var n in ("System Schema Object Label Page Search Trigger Flow ConnectApi Auth Reports Metadata Canvas CommerceBuyGrp Cache EventBus "
            + "ChatterAnswers Compression DataSource Dom Invocable KbManagement QuickAction Support TxnSecurity VisualEditor Wave ApexPages "
            + "String Integer Long Double Decimal Boolean Id Exception List Set Map Soql UserApex Moxygen DataWeaveScriptResource "
            + "SObjectType SObjectField DisplayType SoapType DescribeFieldResult DescribeSObjectResult ChildRelationship RecordTypeInfo "
            + "SObjectDescribeOptions FieldSet FieldSetMember PicklistEntry DataCategory DataCategoryGroupSobjectTypePair FilteredLookupInfo SObjectTypeFields "
            + "DescribeDataCategoryGroupResult DescribeDataCategoryGroupStructureResult DescribeTabSetResult DescribeTabResult "
            + "DescribeColorResult DescribeIconResult DescribeQuickActionResult DescribeQuickActionDefaultValue").Split(' '))
        {
            v.Taken.Add(n);
            v.StaticOnly.Remove(n);
        }
        foreach (var n in "SObjectType ApiName ToString Equals GetHashCode GetType MemberwiseClone Finalize ReferenceEquals getSObjectType fields parents children stripped cloned".Split(' ')) v.Base.Add(n);
        return v;
    }

    // ---------- per-project state ----------

    private sealed class Project
    {
        public readonly Dictionary<string, Obj> Objects = new(IC);
        public readonly Dictionary<string, Obj> ByClr = new(StringComparer.Ordinal);
        public readonly Dictionary<string, Entry> Defined = new(IC);
        public readonly Dictionary<string, Entry> Custom = new(IC);
        public readonly HashSet<string> Mentioned = new(IC);
        public readonly HashSet<string> Accessed = new(IC);
        public readonly HashSet<string> CodeAccessed = new(IC);
        public readonly HashSet<string> Traversed = new(IC);
        public readonly HashSet<string> Subqueries = new(IC);
        public readonly HashSet<string> UserTypes = new(IC);
        public readonly HashSet<string> Activate = new(IC);
        public readonly Dictionary<string, Entry> Resolved = new(IC);
        public Regex AliasRx;
    }

    [ThreadStatic] private static Project project;

    public static void Reset() { project = null; childNamesStore = null; }

    private static Entry Lookup(string name)
    {
        if (project == null || string.IsNullOrEmpty(name)) return null;
        if (project.Resolved.TryGetValue(name, out var hit)) return hit;
        var e = project.Defined.GetValueOrDefault(name) ?? StandardCatalog.Get(name);
        if (e == null && name.Length > 6 && !name.Contains('_'))
            e = StandardCatalog.Associated(name, p => project.Defined.GetValueOrDefault(p) ?? StandardCatalog.Get(p)
                ?? (View.Value.ClrOf.ContainsKey(p) ? new Entry { Name = View.Value.ApiOf[View.Value.ClrOf[p]] } : null));
        return project.Resolved[name] = e;
    }

    private static bool IsBuiltin(string name) => name != null && View.Value.ClrOf.ContainsKey(name);

    // Api name of a catalog object this project may use, or null.
    public static string Known(string name) => project == null || name == null || IsBuiltin(name) ? null : Lookup(name)?.Name;

    public static string Canonical(string name) => project == null || name == null ? null : ClrFor(name) ?? Known(name);
    public static string ApiFor(string clr) => ByClr(clr)?.Name ?? clr;
    public static string ClrFor(string api) => project != null && api != null && project.Objects.TryGetValue(api, out var o) ? o.Clr : null;
    public static bool IsGenerated(string clr) => project != null && clr != null && project.ByClr.TryGetValue(clr, out var o) && !o.Builtin;
    public static Obj ByClr(string clr) => project != null && clr != null ? project.ByClr.GetValueOrDefault(clr) : null;
    public static IEnumerable<Obj> All => project?.Objects.Values ?? Enumerable.Empty<Obj>();
    public static IEnumerable<string> GeneratedNames => All.Where(o => !o.Builtin).Select(o => o.Clr);

    public static string ParentOf(string clr, string rel)
    {
        var o = ByClr(clr);
        return o != null && o.Members.TryGetValue(rel, out var m) && m.Kind == StandardMemberKind.Parent && m.Target != "SObject" ? m.Target : null;
    }

    public static string TypeOfField(string api, string field) => project == null ? null : Lookup(api)?.Find(field)?.Type;

    // ---------- discovery ----------

    private static readonly Regex Ident = new(@"[A-Za-z_]\w*", RegexOptions.Compiled);
    private static readonly Regex Declared = new(@"(?<![\w.])(?:class|interface|enum)\s+([A-Za-z_]\w*)", I | RegexOptions.Compiled);
    private static readonly Regex Query = new(@"\[\s*(?:select|find)\b", I | RegexOptions.Compiled);
    private static readonly Regex From = new(@"\b(?:from|returning)\s+([A-Za-z]\w*)", I | RegexOptions.Compiled);
    private static readonly Regex Returning = new(@",\s*([A-Za-z]\w*)\s*\(", RegexOptions.Compiled);
    private static readonly Regex Path_ = new(@"\b([A-Za-z]\w*)\.(?=([A-Za-z]\w*))", RegexOptions.Compiled);
    private static readonly Regex TriggerOn = new(@"\btrigger\s+\w+\s+on\s+([A-Za-z]\w*)", I | RegexOptions.Compiled);
    private static readonly Regex Quoted = new(@"'([A-Z][A-Za-z0-9]{2,60})'", RegexOptions.Compiled);

    private static readonly HashSet<string> NotAfter = new(("return else do throw insert update upsert delete undelete merge case new when on and or not in like "
        + "select from where by limit offset order group having as with set get nulls extends implements class interface enum then is to of for if while "
        + "public private protected global static final transient virtual override abstract webservice testmethod sharing").Split(' '), IC);

    public static void Begin(IReadOnlyList<string> roots, IReadOnlyList<string> sources, string ns)
    {
        project = null;
        if (ns == "Moxygen" || sources.Count == 0) return;
        childNamesStore = null;
        project = new Project();
        LoadProjectFile(roots);
        LoadMetadata(roots);
        AddLateFields(sources);
        AddLifeSciences(sources);
        AddIndustryFields(roots, sources);
        FindAccessUse(sources);

        var masked = sources.Select(s => SourceScanner.Mask(s ?? "", false)).ToList();
        foreach (var m in masked) foreach (Match d in Declared.Matches(m)) project.UserTypes.Add(d.Groups[1].Value);

        var wanted = new List<string>();
        var seen = new HashSet<string>(IC);
        void Want(string name)
        {
            if (seen.Add(name)) wanted.Add(name);
        }

        for (var s = 0; s < masked.Count; s++)
        {
            var m = masked[s];
            var queries = new List<(int, int)>();
            foreach (Match q in Query.Matches(m))
            {
                var close = SourceScanner.FindClose(m, q.Index);
                if (close < 0) continue;
                queries.Add((q.Index, close));
                var body = m.Substring(q.Index, close - q.Index);
                foreach (Match f in From.Matches(body)) { Want(f.Groups[1].Value); project.Accessed.Add(f.Groups[1].Value); project.Subqueries.Add(f.Groups[1].Value); }
                foreach (Match w in Path_.Matches(body)) { project.Traversed.Add(w.Groups[1].Value); project.CodeAccessed.Add(w.Groups[2].Value); }
                if (body.Contains("returning", StringComparison.OrdinalIgnoreCase))
                    foreach (Match f in Returning.Matches(body)) Want(f.Groups[1].Value);
                foreach (Match w in Ident.Matches(body)) project.Accessed.Add(w.Value);
            }
            var trig = TriggerOn.Match(m);
            if (trig.Success && trig.Index < 200) Want(trig.Groups[1].Value);

            var qi = 0;
            foreach (Match w in Ident.Matches(m))
            {
                var word = w.Value;
                project.Mentioned.Add(word);
                var before = SourceScanner.PrevNonSpace(m, w.Index - 1);
                var prev = before < 0 ? '\0' : m[before];
                var after = SourceScanner.NextNonSpace(m, w.Index + w.Length);
                var next = after < m.Length ? m[after] : '\0';
                if (prev == '.')
                {
                    project.Accessed.Add(word);
                    var owner = WordBefore(m, SourceScanner.PrevNonSpace(m, before - 1));
                    if (!IC.Equals(owner, "System") && !IC.Equals(owner, "Schema") && !IC.Equals(owner, "this"))
                    {
                        project.CodeAccessed.Add(word);
                        if (next is '.' or '[' or '?') project.Traversed.Add(word);
                    }
                }
                else if (next == '=' && prev is '(' or ',') { project.Accessed.Add(word); project.CodeAccessed.Add(word); project.Traversed.Add(word); }
                while (qi < queries.Count && queries[qi].Item2 < w.Index) qi++;
                if (qi < queries.Count && queries[qi].Item1 < w.Index) continue;
                if (word.Length < 3 || seen.Contains(word) || word.Contains('_')) continue;
                var use = Classify(m, w.Index, w.Length, before, prev, after, next);
                if (use == Use.None) continue;
                if (IsBuiltin(word)) { Want(word); continue; }
                if (!Candidate(word, use)) continue;
                if (use == Use.Token)
                {
                    var member = Ident.Match(m, after);
                    var e = Lookup(word);
                    if (!char.IsUpper(word[0]) || !(member.Value is var mv && (IC.Equals(mv, "SObjectType") || IC.Equals(mv, "class") || IC.Equals(mv, "getSObjectType") || e.Find(mv) != null || IC.Equals(mv, "Id")))) continue;
                    if (!IC.Equals(mv, "SObjectType") && !IC.Equals(mv, "class") && Regex.IsMatch(m, @"[\w>\]]\s+" + Regex.Escape(word) + @"\s*[=;,):]")) continue;
                }
                Want(word);
            }

            var src = sources[s] ?? "";
            if (src.Contains('\''))
            {
                foreach (Match q in Quoted.Matches(src))
                    if (q.Groups[1].Value.Skip(1).Any(char.IsUpper) && StandardCatalog.Contains(q.Groups[1].Value) && !IsBuiltin(q.Groups[1].Value) && Lookup(q.Groups[1].Value).Name == q.Groups[1].Value)
                        project.Activate.Add(q.Groups[1].Value);
                if (src.Contains("from", StringComparison.OrdinalIgnoreCase))
                    foreach (Match f in From.Matches(src))
                        if (m[f.Index] == '\u0001' && Known(f.Groups[1].Value) is { } k) project.Activate.Add(k);
            }
        }

        if (project.CodeAccessed.Any(a => a.StartsWith("Permissions", StringComparison.OrdinalIgnoreCase)) && project.Mentioned.Contains("PermissionSet")) Want("PermissionSet");
        ActivateResourceObjects(roots);
        foreach (var name in wanted) Select(name);
        foreach (var name in metadataObjects) if (project.Mentioned.Contains(name) && Candidate(name, Use.Type)) Select(name);
        Expand();
        foreach (var o in project.Objects.Values) BuildMembers(o);
        var aliases = project.Objects.Values.Where(o => !o.Builtin && o.Clr != o.Name).Select(o => Regex.Escape(o.Name)).ToList();
        if (aliases.Count > 0) project.AliasRx = new Regex(@"(?<![\w])(" + string.Join("|", aliases) + @")\b", I);
    }

    private enum Use { None, Type, Token, Qualified }

    private static bool Candidate(string word, Use use)
    {
        if (Lookup(word) == null) return false;
        if (use == Use.Qualified) return true;
        if (project.UserTypes.Contains(word)) return false;
        var v = View.Value;
        return !v.Taken.Contains(word) || (use == Use.Type && v.StaticOnly.Contains(word));
    }

    private static string WordBefore(string m, int end)
    {
        if (end < 0 || !SourceScanner.IsIdent(m[end])) return "";
        var i = end;
        while (i > 0 && SourceScanner.IsIdent(m[i - 1])) i--;
        return m.Substring(i, end - i + 1);
    }

    private static Use Classify(string m, int at, int len, int before, char prev, int after, char next)
    {
        if (prev == '.')
        {
            var q = WordBefore(m, SourceScanner.PrevNonSpace(m, before - 1));
            return IC.Equals(q, "Schema") || IC.Equals(q, "SObjectType") ? Use.Qualified : Use.None;
        }
        if (prev == '@') return Use.None;
        var prior = WordBefore(m, before);
        if (IC.Equals(prior, "new")) return next == '(' || next == '[' ? Use.Type : Use.None;
        if (IC.Equals(prior, "instanceof")) return Use.Type;
        if (prior.Length > 0 && !NotAfter.Contains(prior)) return Use.None;
        if (prior.Length > 0 && IC.Equals(prior, "when")) return Use.None;
        if (prior.Length > 0 && prior.ToLowerInvariant() is "upsert" or "insert" or "update" or "delete" or "undelete" or "merge" or "new" or "on" or "interface" or "enum") return Use.None;
        if (prior.Length > 0 && next != '.' && prior.ToLowerInvariant() is "return" or "throw" or "case" or "else" or "do" or "get" or "set") return Use.None;
        if (prior.Length > 0 && (IC.Equals(prior, "extends") || IC.Equals(prior, "implements") || IC.Equals(prior, "class"))) return Use.None;
        if (next == '.') return prev is '(' or ',' or '=' or ';' or '{' or '}' or ':' or '!' or '&' or '|' or '?' or '\0' || prior.Length > 0 ? Use.Token : Use.None;
        if (next is '>' or ',' && prev is '<' or ',')
        {
            var open = m.LastIndexOf('<', at);
            if (open < 0 || at - open > 200) return Use.None;
            var inner = m.Substring(open + 1, at - open - 1);
            if (inner.IndexOfAny(new[] { ';', '(', ')', '{', '}', '=', '&', '|' }) >= 0) return Use.None;
            return WordBefore(m, SourceScanner.PrevNonSpace(m, open - 1)).Length > 0 ? Use.Type : Use.None;
        }
        if (prev == '(' && next == ')')
        {
            var n = SourceScanner.NextNonSpace(m, after + 1);
            var c = n < m.Length ? m[n] : '\0';
            var caller = WordBefore(m, SourceScanner.PrevNonSpace(m, before - 1));
            if (caller.Length > 0 && !IC.Equals(caller, "return")) return Use.None;
            return char.IsLetter(c) || c is '(' or '[' or '_' ? Use.Type : Use.None;
        }
        var k = after;
        if (next == '[')
        {
            var c = SourceScanner.NextNonSpace(m, after + 1);
            if (c >= m.Length || m[c] != ']') return Use.None;
            k = SourceScanner.NextNonSpace(m, c + 1);
        }
        else if (k == at + len) return Use.None;
        if (k >= m.Length || !(char.IsLetter(m[k]) || m[k] == '_')) return Use.None;
        var e = k;
        while (e < m.Length && SourceScanner.IsIdent(m[e])) e++;
        if (NotAfter.Contains(m.Substring(k, e - k))) return Use.None;
        var f = SourceScanner.NextNonSpace(m, e);
        if (f >= m.Length) return Use.None;
        var t = m[f];
        if (t == '(')
        {
            // A method signature: modifiers or a line start precede the return type.
            return prior.Length > 0 || prev is ';' or '{' or '}' or ')' ? Use.Type : Use.None;
        }
        return t is '=' or ';' or ',' or ')' or ':' or '{' ? Use.Type : Use.None;
    }

    private static Obj Select(string name)
    {
        if (project.Objects.TryGetValue(name, out var o)) return o;
        var v = View.Value;
        var e = Lookup(name);
        if (v.ClrOf.TryGetValue(name, out var clr))
        {
            if (e == null || name.Equals("AggregateResult", StringComparison.OrdinalIgnoreCase) || name.Equals("Name", StringComparison.OrdinalIgnoreCase)) return null;
            o = new Obj { Entry = e, Name = v.ApiOf[clr], Clr = clr, Builtin = true };
        }
        else
        {
            if (e == null) return null;
            var clash = v.Taken.Contains(e.Name) || project.UserTypes.Contains(e.Name);
            o = new Obj { Entry = e, Name = e.Name, Clr = clash ? e.Name + "SObject" : e.Name };
        }
        o.Defined = project.Defined.ContainsKey(o.Name);
        project.Objects[o.Name] = o;
        project.ByClr[o.Clr] = o;
        return o;
    }

    private static bool HasMember(Obj o, string member) =>
        View.Value.Base.Contains(member) || (o.Builtin && View.Value.Objects[o.Name].ContainsKey(member));

    private static string Single(Field f) => f.ReferenceTo != null && !f.ReferenceTo.Contains(',') ? f.ReferenceTo : null;

    // Pulls in the objects reached through relationships the project touches.
    private static void Expand()
    {
        var queue = new Queue<(Obj, int)>(project.Objects.Values.Select(o => (o, 0)));
        void Reach(string target, int depth)
        {
            if (target == null || project.Objects.ContainsKey(target) || target.Contains("__")) return;
            if (Select(target) is { } t) queue.Enqueue((t, depth + 1));
        }
        while (queue.Count > 0)
        {
            var (o, depth) = queue.Dequeue();
            if (depth > 3) continue;
            foreach (var f in o.Entry.Fields)
            {
                var rel = f.ParentName;
                if (rel != null && project.Traversed.Contains(rel) && !HasMember(o, rel)) Reach(Single(f), depth);
            }
            foreach (var c in o.Entry.Children)
                if ((project.Traversed.Contains(c.Name) || project.Subqueries.Contains(c.Name)) && !HasMember(o, c.Name)) Reach(c.Target, depth);
        }
    }

    // Custom lookups to catalog objects need the target class.
    public static void Include(IEnumerable<CustomObject> custom)
    {
        if (project == null) return;
        var added = false;
        foreach (var c in custom) if (!c.Name.Contains("__") && !project.Objects.ContainsKey(c.Name) && Known(c.Name) != null && Select(c.Name) != null) added = true;
        foreach (var f in custom.SelectMany(c => c.Fields))
        {
            var t = f.ReferenceTo?.Trim();
            if (string.IsNullOrEmpty(t) || t.Contains(',') || t.Contains("__") || project.Objects.ContainsKey(t)) continue;
            if (Select(t) != null) added = true;
        }
        if (!added) return;
        Expand();
        foreach (var o in project.Objects.Values) { o.Members.Clear(); o.SelfNamed = null; o.ExtraFields.Clear(); o.ExtraChildren.Clear(); BuildMembers(o); }
        var aliases = project.Objects.Values.Where(o => !o.Builtin && o.Clr != o.Name).Select(o => Regex.Escape(o.Name)).ToList();
        project.AliasRx = aliases.Count > 0 ? new Regex(@"(?<![\w])(" + string.Join("|", aliases) + @")\b", I) : null;
    }

    private static string TargetClr(string api)
    {
        if (api == null) return "SObject";
        if (View.Value.ClrOf.TryGetValue(api, out var clr)) return clr;
        return project.Objects.TryGetValue(api, out var o) ? o.Clr : "SObject";
    }

    internal static string ClrType(string type) => type switch
    {
        "BOOLEAN" => "bool?", "INTEGER" => "int?", "LONG" => "long?",
        "DOUBLE" or "CURRENCY" or "PERCENT" => "decimal?",
        "DATE" => "Date", "DATETIME" => "Datetime", "TIME" => "Time",
        "REFERENCE" or "ID" => "ID", "BASE64" => "Blob",
        "ANYTYPE" or "COMPLEXVALUE" or "JSON" or "LOCATION" => "object",
        "ADDRESS" => "Apex.System.Address",
        _ => "string"
    };

    private static readonly Regex ValidIdent = new(@"^[A-Za-z]\w*$", RegexOptions.Compiled);

    private static readonly HashSet<string> ActivityTargets = new("Account,ApprovalSubmission,ApprovalSubmissionDetail,ApprovalWorkItem,Asset,AssetRelationship,Campaign,Case,ChangeRequest,CommSubscriptionConsent,ContactRequest,Contract,ContractLineItem,CreditMemo,Entitlement,Image,Incident,Invoice,LegalEntity,ListEmail,LiveAgentSession,LiveChatTranscript,Location,Opportunity,Order,PartyConsent,PrivacyRTBFRequest,Problem,ProcessException,Product2,ServiceContract,Solution,WorkOrder,WorkOrderLineItem,WorkPlan,WorkPlanTemplate,WorkPlanTemplateEntry,WorkStep,WorkStepTemplate".Split(','), IC);

    private static void BuildMembers(Obj o)
    {
        var v = View.Value;
        void Add(Member m)
        {
            if (!ValidIdent.IsMatch(m.Name) || HasMember(o, m.Name)) return;
            if (IC.Equals(m.Name, o.Clr))
            {
                if (!o.Builtin && m.Kind == StandardMemberKind.Field && project.CodeAccessed.Contains(m.Name)) o.SelfNamed ??= m;
                return;
            }
            o.Members.TryAdd(m.Name, m);
        }
        var schema = o.Builtin ? v.Schema.GetValueOrDefault(o.Name) : null;
        foreach (var f in o.Entry.Fields)
        {
            if (f.Name.Contains("__")) continue;
            if (o.Builtin && !project.CodeAccessed.Contains(f.Name) && !(f.ParentName is { } p && project.Traversed.Contains(p))) continue;
            if (o.Builtin && (HasMember(o, f.Name) || f.Type == "ADDRESS" || o.Name.EndsWith("ChangeEvent"))) continue;
            if (o.Builtin && schema?.Contains(f.Name) != true) o.ExtraFields.Add(f.Name);
            if (f.Name == "ChangeEventHeader") { Add(new Member(f.Name, "Apex.System.EventBus.ChangeEventHeader", StandardMemberKind.Field, f.Name, null, "HEADER")); continue; }
            if (f.Type == "ADDRESS" && (o.Builtin || !f.Name.EndsWith("Address"))) continue;
            Add(new Member(f.Name, ClrType(f.Type), StandardMemberKind.Field, f.Name, null, f.Type));
        }
        foreach (var f in o.Entry.Fields)
        {
            var rel = f.ParentName;
            if (rel == null || f.Name.Contains("__") || (o.Builtin && (!project.Traversed.Contains(rel) || HasMember(o, f.Name) || o.Name.EndsWith("ChangeEvent")))) continue;
            var target = TargetClr(Single(f));
            if (!o.Builtin && o.Name == "SubjectAssignment" && rel == "Subject") { o.SelfNamed ??= new Member(rel, target, StandardMemberKind.Parent, rel, target, null); continue; }
            Add(new Member(rel, target, StandardMemberKind.Parent, rel, target, null));
        }
        // Objects that activities can relate to expose Tasks and Events.
        if (o.Builtin && project.Mentioned.Contains("getChildRelationships") && ActivityTargets.Contains(o.Name))
            foreach (var (rel, target) in new[] { ("Tasks", "Task"), ("Events", "Event") })
                if (project.Objects.ContainsKey(target) && !HasMember(o, rel) && !o.Entry.Children.Any(c => IC.Equals(c.Name, rel)))
                    o.ExtraChildren.Add(new StandardCatalog.Child(rel, target, "WhatId", false));
        AddAccessMember(o);
        foreach (var c in ChildrenOf(o))
        {
            if (c.Name.Contains("__") || HasMember(o, c.Name)) continue;
            if (!(project.Traversed.Contains(c.Name) || project.Subqueries.Contains(c.Name)))
            {
                // Code that walks getChildRelationships() expects links to the objects it uses.
                if (o.Builtin && project.Mentioned.Contains("getChildRelationships") && project.Objects.ContainsKey(c.Target)) o.ExtraChildren.Add(c);
                continue;
            }
            var target = TargetClr(c.Target);
            if (target == "SObject") continue;
            if (o.Builtin) o.ExtraChildren.Add(c);
            Add(new Member(c.Name, "List<" + target + ">", StandardMemberKind.Children, c.Name, target, null));
        }
    }

    // ---------- clashes ----------

    // Schema.X, and bare X where X is a static System class, name the renamed sObject class.
    public static string Preprocess(string apex)
    {
        if (project?.AliasRx == null || string.IsNullOrEmpty(apex) || !project.AliasRx.IsMatch(apex)) return apex;
        var m = SourceScanner.Mask(apex, false);
        var queries = new List<(int, int)>();
        foreach (Match q in Query.Matches(m))
        {
            var close = SourceScanner.FindClose(m, q.Index);
            if (close > 0) queries.Add((q.Index, close));
        }
        var edits = new List<(int, int, string)>();
        foreach (Match w in project.AliasRx.Matches(m))
        {
            if (queries.Any(q => w.Index > q.Item1 && w.Index < q.Item2)) continue;
            var o = project.Objects[w.Value];
            var before = SourceScanner.PrevNonSpace(m, w.Index - 1);
            var prev = before < 0 ? '\0' : m[before];
            var after = SourceScanner.NextNonSpace(m, w.Index + w.Length);
            var next = after < m.Length ? m[after] : '\0';
            if (prev == '.')
            {
                var qEnd = SourceScanner.PrevNonSpace(m, before - 1);
                var q = WordBefore(m, qEnd);
                if (!IC.Equals(q, "Schema")) continue;
                var start = qEnd - q.Length + 1;
                var b2 = SourceScanner.PrevNonSpace(m, start - 1);
                if (b2 >= 0 && m[b2] == '.') continue;
                edits.Add((start, w.Index + w.Length - start, o.Clr));
                continue;
            }
            if (project.UserTypes.Contains(o.Name) || !View.Value.StaticOnly.Contains(o.Name)) continue;
            var use = Classify(m, w.Index, w.Length, before, prev, after, next);
            if (use == Use.Type) edits.Add((w.Index, w.Length, o.Clr));
            else if (use == Use.Token)
            {
                var member = Ident.Match(m, after);
                if (!IC.Equals(member.Value, "SObjectType") && Wide6ACompat.IsVariable(m, w.Value, o.Name)) continue;
                var n2 = SourceScanner.NextNonSpace(m, member.Index + member.Length);
                if ((n2 >= m.Length || m[n2] != '(') && (IC.Equals(member.Value, "SObjectType") || o.Entry.Find(member.Value) != null))
                    edits.Add((w.Index, w.Length, o.Clr));
            }
        }
        return edits.Count == 0 ? apex : SourceScanner.Apply(apex, edits);
    }

    private static readonly Regex SoqlType = new(@"(?<=\bSoql\.\w+<)(\w+)(?=>)", RegexOptions.Compiled);

    // Inline queries carry the table name as written.
    public static string Postprocess(string code)
    {
        if (project == null || code == null || project.Objects.Count == 0 || !code.Contains("Soql.")) return code;
        return SoqlType.Replace(code, x => project.Objects.TryGetValue(x.Value, out var o) && !o.Builtin ? o.Clr : x.Value);
    }

    // ---------- emission ----------

    private static string Q(string s) => s == null ? "null" : "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n")
        .Replace("\u001f", "\\u001f").Replace("\u001e", "\\u001e") + "\"";
    private static string Arr(IEnumerable<string> items) => "new string[] { " + string.Join(", ", items.Select(Q)) + " }";
    private static string Full(string clr) => clr == "SObject" ? "SObject" : "global::Apex.SObjects." + clr;

    private static string Accessor(Member m, string self)
    {
        var r = self == null ? "" : self + ".";
        var me = self ?? "this";
        var key = Q(m.Key);
        const string A = "GeneratedFieldAccess.";
        switch (m.Kind)
        {
            case StandardMemberKind.Parent:
                return $"    public {Full(m.Target)} {m.Name} {{ get => {A}Parent<{Full(m.Target)}>({me}, {key}); set => {r}AssignParent({key}, value); }}";
            case StandardMemberKind.Children:
                return $"    public Apex.System.List<{Full(m.Target)}> {m.Name} => RelationshipAccess.Children<{Full(m.Target)}>({me}, {key});";
        }
        var g = $"{r}get({key})";
        var getter = m.Clr switch
        {
            "bool?" => $"{A}Flag({g}) ?? false", "int?" => $"{A}Int({g})", "long?" => $"{A}Long({g})", "decimal?" => $"{A}Number({g})",
            "Date" => $"{A}Day({g})", "Datetime" => $"{A}Stamp({g})", "ID" => $"{A}Ref({g})",
            "Time" or "Blob" => $"{g} as {m.Clr}", "object" => g, "string" => $"{A}Text({g})",
            "Apex.System.Address" => $"Apex.System.Address.FromRecord({me}, {Q(m.Key[..^7])})",
            _ => $"{g} as {m.Clr}"
        };
        if (m.Clr == "Apex.System.Address") return $"    public {m.Clr} {m.Name} => {getter};";
        return $"    public {m.Clr} {m.Name} {{ get => {getter}; set => {r}put({key}, value); }}";
    }

    private static string Define(Entry e, IEnumerable<Field> fields, IEnumerable<StandardCatalog.Child> children) =>
        $"        SchemaCatalog.DefineProjectObject({Q(e.Name)}, {Q(e.Prefix)}, {Q(e.Flags)}, {Q(e.CustomSetting)}, "
        + Arr(fields.Select(f => string.Join('\u001f', f.Name, f.Type, f.ReferenceTo ?? "", f.Relationship ?? "", f.Picklist == null ? "" : string.Join('\u001e', f.Picklist))))
        + ", " + Arr(children.Select(c => string.Join('\u001f', c.Name, c.Target, c.Field))) + ");";

    public static string Emit()
    {
        if (project == null) return null;
        var reg = new StringBuilder();
        var body = new StringBuilder();
        var ext = new StringBuilder();
        var objs = project.Objects.Values.OrderBy(o => o.Name, StringComparer.Ordinal).ToList();

        foreach (var e in project.Defined.Values.Where(e => !IsBuiltin(e.Name)).OrderBy(e => e.Name, StringComparer.Ordinal))
            reg.AppendLine(Define(e, e.Fields.Where(f => !f.Name.Contains("__")), e.Children.Where(c => !c.Name.Contains("__"))));
        foreach (var e in project.Defined.Values.Where(e => !IsBuiltin(e.Name) && fromFile.Contains(e.Name)).OrderBy(e => e.Name, StringComparer.Ordinal))
            reg.AppendLine($"        SchemaCatalog.MaterializeProjectObject({Q(e.Name)});");

        foreach (var o in objs)
        {
            if (!o.Builtin)
            {
                reg.AppendLine($"        SchemaCatalog.ActivateCatalogObject({Q(o.Name)}, {Q(o.Clr)}, () => new {Full(o.Clr)}());");
                body.AppendLine($"public class {o.Clr} : SObject").AppendLine("{");
                body.AppendLine($"    public {o.Clr}() : base({Q(o.Name)}) {{ }}");
                body.AppendLine($"    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType({Q(o.Name)});");
                body.AppendLine("    public static Apex.System.SObjectType getSObjectType() => SObjectType;");
                if (o.Entry?.Find("SobjectType") != null) body.AppendLine("    public string SobjectType { get => (string)get(\"SobjectType\"); set => put(\"SobjectType\", value); }");
                foreach (var m in o.Members.Values) body.AppendLine(Accessor(m, null));
                body.AppendLine("}").AppendLine();
                if (o.SelfNamed != null)
                {
                    var own = "MoxygenCatalog" + o.Clr;
                    ext.AppendLine($"    internal static {own} MoxygenCatalog(this {Full(o.Clr)} record) => new {own}(record);");
                    body.AppendLine($"internal sealed class {own}").AppendLine("{");
                    body.AppendLine($"    private readonly SObject record;\n    internal {own}(SObject record) {{ this.record = record; }}");
                    body.AppendLine(Accessor(o.SelfNamed, "record")).AppendLine("}").AppendLine();
                }
                continue;
            }
            if (o.Defined)
            {
                var extra = o.Entry.Fields.Where(f => o.ExtraFields.Contains(f.Name)).ToList();
                if (extra.Count > 0) reg.AppendLine(Define(o.Entry, extra, Array.Empty<StandardCatalog.Child>()));
            }
            else if (o.ExtraFields.Count > 0) reg.AppendLine($"        SchemaCatalog.ExtendFromCatalog({Q(o.Name)}, {string.Join(", ", o.ExtraFields.Select(Q))});");
            foreach (var c in o.ExtraChildren) reg.AppendLine($"        SchemaCatalog.LinkCatalogChild({Q(o.Name)}, {Q(c.Name)}, {Q(c.Target)}, {Q(c.Field)});");
            if (o.Members.Count == 0) continue;
            var holder = "MoxygenCatalog" + o.Clr;
            ext.AppendLine($"    internal static {holder} MoxygenCatalog(this {Full(o.Clr)} record) => new {holder}(record);");
            body.AppendLine($"internal sealed class {holder}").AppendLine("{");
            body.AppendLine($"    private readonly SObject record;\n    internal {holder}(SObject record) {{ this.record = record; }}");
            foreach (var m in o.Members.Values) body.AppendLine(Accessor(m, "record"));
            body.AppendLine("}").AppendLine();
        }
        foreach (var name in project.Activate.Where(n => !project.Objects.ContainsKey(n)).OrderBy(n => n, StringComparer.Ordinal))
            reg.AppendLine($"        SchemaCatalog.ActivateCatalogObject({Q(name)}, null, null);");
        if (reg.Length == 0 && body.Length == 0) return null;

        var sb = new StringBuilder("using Apex.System;\n\nnamespace Apex.SObjects;\n\ninternal static class MoxygenCatalogRegistration\n{\n");
        sb.AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]\n    internal static void Register()\n    {");
        sb.Append(reg).AppendLine("    }").Append(ext).AppendLine("}").AppendLine().Append(body);
        return sb.ToString();
    }
}
