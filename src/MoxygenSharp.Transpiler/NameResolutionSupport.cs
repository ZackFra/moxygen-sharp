using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Resolves Apex names before parsing: namespace qualifiers, annotations, letter case,
// test visibility and inner types that share a name with a member.
internal static partial class NameResolutionSupport
{
    private static readonly StringComparer IC = StringComparer.OrdinalIgnoreCase;
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant;

    private static Dictionary<string, T> Dict<T>() => new(IC);
    private static HashSet<string> Words(string words) => new(words.Split(' ', StringSplitOptions.RemoveEmptyEntries), IC);
    private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static readonly HashSet<string> Modifiers = Words("public private protected global static final transient virtual override abstract testmethod webservice with without inherited sharing");
    private static readonly HashSet<string> Keywords = Words("abstract break catch class continue do else enum extends false final finally for if implements instanceof interface new null override private protected public return static super switch this throw transient trigger try void while true global virtual testmethod webservice insert update upsert delete undelete merge when on extends");
    private static readonly HashSet<string> StatementWords = Words("return else do throw insert update upsert delete undelete merge case new");
    private static readonly HashSet<string> Primitives = Words("Boolean Decimal Double Integer Long Object String");
    private static readonly Regex TokenRx = new(@"^[A-Za-z]\w*__(c|mdt|e)$", I);

    // Annotations that have a runtime attribute. Every other annotation only informs the Salesforce platform.
    private static readonly Dictionary<string, string> Annotations = "IsTest TestVisible TestSetup Future InvocableMethod InvocableVariable AuraEnabled RemoteAction ReadOnly SuppressWarnings"
        .Split(' ').ToDictionary(a => a, a => a, IC);

    private static readonly HashSet<string> SchemaTypes = Words("SObjectType SObjectField DisplayType SoapType DescribeFieldResult DescribeSObjectResult ChildRelationship RecordTypeInfo SObjectDescribeOptions FieldSet FieldSetMember DescribeDataCategoryGroupResult DescribeDataCategoryGroupStructureResult DataCategory DataCategoryGroupSobjectTypePair DescribeTabSetResult DescribeTabResult DescribeColorResult DescribeIconResult DescribeQuickActionResult DescribeQuickActionDefaultValue FilteredLookupInfo SObjectTypeFields");

    private static readonly HashSet<string> StandardTokens = new(typeof(ApexTranspiler)
        .GetField("StandardTypeNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) as IEnumerable<string> ?? Array.Empty<string>());

    // ---------- model ----------

    private sealed class Sym
    {
        public string Name, Emit, Type;
        public bool Static, Runtime;
        public List<string> Overloads;
        public readonly HashSet<string> Exact = new(StringComparer.Ordinal);
        public string For(string use) => Runtime && Exact.Contains(use) ? use : Emit ?? Name;
    }

    private sealed class TypeSym
    {
        public string Name, Emit, Kind = "class";
        public TypeSym Outer;
        public bool User, IsSObject, Open;
        public readonly List<string> Bases = new();
        public readonly Dictionary<string, Sym> Fields = Dict<Sym>();
        public readonly Dictionary<string, Sym> Methods = Dict<Sym>();
        public readonly Dictionary<string, TypeSym> Nested = Dict<TypeSym>();
        public string Out => Emit ?? Name;
        public string Path => Outer == null ? Out : Outer.Path + "." + Out;
        public bool IsEnum => Kind == "enum";

        public Sym Add(bool method, string name, string type, bool isStatic)
        {
            var table = method ? Methods : Fields;
            if (!table.TryGetValue(name, out var s)) table[name] = s = new Sym { Name = name, Type = type, Static = isStatic, Runtime = !User };
            else if (!User && char.IsUpper(s.Name[0]) && char.IsLower(name[0]) && !IsSObject && !IsEnum) s.Name = name;
            s.Exact.Add(name);
            return s;
        }
    }

    private sealed class World
    {
        public readonly Dictionary<string, TypeSym> Top = Dict<TypeSym>();
        public readonly Dictionary<string, Sym> AnyMethod = Dict<Sym>();
        public readonly Dictionary<string, Sym> AnyField = Dict<Sym>();
        public readonly Dictionary<string, string> EnumLabels = Dict<string>();
        public readonly List<TypeSym> UserTypes = new();
        public TypeSym SystemClass, SchemaClass;
        public bool UserIdField;

        public World()
        {
            var rt = Runtime.Value;
            foreach (var kv in rt.Top) Top[kv.Key] = kv.Value;
            foreach (var kv in rt.Methods) AnyMethod[kv.Key] = kv.Value;
            foreach (var kv in rt.Fields) AnyField[kv.Key] = kv.Value;
            SystemClass = rt.Top["System"];
            SchemaClass = rt.Top["Schema"];
        }

        public TypeSym Find(string type, TypeSym scope)
        {
            if (string.IsNullOrEmpty(type)) return null;
            type = type.Trim();
            if (type.EndsWith("]")) return Runtime.Value.Top.GetValueOrDefault("List");
            var g = type.IndexOf('<');
            if (g >= 0) type = type.Substring(0, g).Trim();
            var parts = type.Split('.');
            var start = 0;
            TypeSym t;
            if (parts.Length > 1 && Eq(parts[0], "System")) { t = Runtime.Value.Top.GetValueOrDefault(parts[1].Trim()); start = 1; }
            else if (parts.Length > 1 && Eq(parts[0], "Schema")) { t = SchemaMember(parts[1].Trim()); start = 1; }
            else t = Lookup(parts[0].Trim(), scope);
            for (var i = start + 1; t != null && i < parts.Length; i++) t = NestedOf(t, parts[i].Trim());
            return t;
        }

        public TypeSym Lookup(string name, TypeSym scope)
        {
            for (var s = scope; s != null; s = s.Outer)
            {
                var n = NestedOf(s, name);
                if (n != null) return n;
                if (Eq(s.Name, name) && s.Outer != null) return s;
            }

            return Top.GetValueOrDefault(name);
        }

        public TypeSym SchemaMember(string name)
        {
            if (SchemaClass.Nested.TryGetValue(name, out var n)) return n;
            var rt = Runtime.Value.Top.GetValueOrDefault(name);
            if (rt != null && (rt.IsSObject || SchemaTypes.Contains(name) || rt.Name is "SObject" or "AggregateResult")) return rt;
            return Top.TryGetValue(name, out var t) && t.IsSObject ? t : null;
        }

        public IEnumerable<TypeSym> Chain(TypeSym t, int depth = 0)
        {
            if (t == null || depth > 16) yield break;
            yield return t;
            foreach (var b in t.Bases)
            {
                var bt = t.User ? Find(b, t.Outer) : t.Outer?.Nested.GetValueOrDefault(b) ?? Runtime.Value.Top.GetValueOrDefault(b);
                if (bt == t) continue;
                foreach (var x in Chain(bt, depth + 1)) yield return x;
            }
        }

        public TypeSym NestedOf(TypeSym t, string name)
        {
            if (t.Nested.TryGetValue(name, out var n)) return n;
            if (!t.User || t.Bases.Count == 0) return null;
            foreach (var x in Chain(t)) if (x.Nested.TryGetValue(name, out n)) return n;
            return null;
        }

        public Sym Member(TypeSym t, string name, bool method, out TypeSym owner)
        {
            owner = t;
            if (t == null) return null;
            if ((method ? t.Methods : t.Fields).TryGetValue(name, out var s)) return s;
            if (t.Bases.Count > 0)
            {
                foreach (var x in Chain(t))
                {
                    if ((method ? x.Methods : x.Fields).TryGetValue(name, out s)) { owner = x; return s; }
                }
            }

            owner = null;
            return null;
        }

        public Sym Member(TypeSym t, string name, bool method) => Member(t, name, method, out _);

        // True when the hierarchy reaches a type this pass does not know.
        public bool IsOpen(TypeSym t) => Chain(t).Any(x => x.Open || x.User && x.Bases.Any(b => Find(b, x.Outer) == null));
    }

    // ---------- runtime symbols ----------

    private sealed class RuntimeModel
    {
        public readonly Dictionary<string, TypeSym> Top = Dict<TypeSym>();
        public readonly Dictionary<string, Sym> Methods = Dict<Sym>();
        public readonly Dictionary<string, Sym> Fields = Dict<Sym>();
        public readonly Dictionary<string, Sym> Extensions = Dict<Sym>();
    }

    private static readonly Lazy<RuntimeModel> Runtime = new(LoadRuntime);
    private static readonly Regex RtType = new(@"\G[ \t]*((?:\[[^\]\n]*\]\s*)*)((?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|new|unsafe)\s+)*)(class|interface|enum|struct|record)\s+(?:struct\s+|class\s+)?(\w+)");
    private static readonly Regex RtMember = new(@"^[ \t]*(?:\[[^\]\n]*\]\s*)*(public|protected)\s+((?:(?:static|virtual|override|abstract|new|readonly|const|sealed|async|extern|unsafe|required|partial)\s+)*)([\w.<>?,\[\]: ]+?)\s+@?(\w+)\s*(?:<[\w, ]+>)?\s*(\(|=|;|\{|$)");

    private static void AddAny(Dictionary<string, Sym> table, string name, bool runtime)
    {
        if (!table.TryGetValue(name, out var s)) table[name] = s = new Sym { Name = name, Runtime = true };
        else if (runtime && char.IsUpper(s.Name[0]) && char.IsLower(name[0])) s.Name = name;
        s.Exact.Add(name);
    }

    private static string MapType(string t)
    {
        t = t.Trim().Replace("global::", "").Replace("Apex.System.", "").Replace("Apex.SObjects.", "").TrimEnd('?');
        return t switch { "string" => "String", "int" => "Integer", "long" => "Long", "double" => "Double", "decimal" => "Decimal", "bool" => "Boolean", "object" => "Object", _ => t };
    }

    private static RuntimeModel LoadRuntime()
    {
        var rt = new RuntimeModel();
        var asm = typeof(NameResolutionSupport).Assembly;
        foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith("RtSrc.") || n == "SchemaCatalog.source").OrderBy(n => n, StringComparer.Ordinal))
        {
            using var reader = new StreamReader(asm.GetManifestResourceStream(res));
            var src = reader.ReadToEnd();
            var ns = Regex.Match(src, @"(?m)^namespace\s+([\w.]+)").Groups[1].Value;
            var masked = SourceScanner.Mask(Regex.Replace(src, @"'(\\.|[^'\\\n])'", " 0 "), true);
            if (ns is "Apex.System" or "Apex.SObjects") ScanRuntime(masked, 0, masked.Length, null, ns == "Apex.SObjects", rt);
            else if (ns == "ConnectApi")
            {
                if (!rt.Top.TryGetValue("ConnectApi", out var c)) rt.Top["ConnectApi"] = c = new TypeSym { Name = "ConnectApi", Open = true };
                ScanRuntime(masked, 0, masked.Length, c, false, rt);
            }

            foreach (Match m in Regex.Matches(masked, @"public\s+static\s+[\w.<>?,\[\]]+\s+(\w+)\s*(?:<[^>]*>)?\s*\(\s*this\s"))
            {
                AddAny(rt.Methods, m.Groups[1].Value, true);
                AddAny(rt.Extensions, m.Groups[1].Value, true);
            }
        }

        foreach (var n in "System Schema Object Label".Split(' '))
            if (!rt.Top.ContainsKey(n)) rt.Top[n] = new TypeSym { Name = n, Open = true };
        rt.Top["System"].Add(true, "assertNotEquals", "void", true);
        rt.Top["System"].Add(true, "runAs", null, true);
        foreach (var n in "toString equals hashCode clone".Split(' ')) AddAny(rt.Methods, n, true);
        return rt;
    }

    private static void ScanRuntime(string m, int start, int end, TypeSym owner, bool sobjects, RuntimeModel rt)
    {
        var i = start;
        while (i < end)
        {
            var lineEnd = m.IndexOf('\n', i);
            if (lineEnd < 0 || lineEnd > end) lineEnd = end;
            var t = RtType.Match(m, i);
            if (t.Success)
            {
                var mods = t.Groups[2].Value;
                var open = m.IndexOf('{', i);
                var semi = m.IndexOf(';', i);
                var visible = mods.Contains("public") || owner?.Kind == "interface";
                if (open < 0 || semi >= 0 && semi < open)
                {
                    if (visible) Declare(rt, owner, t.Groups[4].Value, t.Groups[3].Value, sobjects);
                    i = semi < 0 ? end : semi + 1;
                    continue;
                }

                var close = SourceScanner.FindClose(m, open);
                if (close < 0) return;
                if (visible)
                {
                    var sym = Declare(rt, owner, t.Groups[4].Value, t.Groups[3].Value, sobjects);
                    var header = m.Substring(t.Index + t.Length, open - t.Index - t.Length);
                    var colon = header.IndexOf(':');
                    if (colon >= 0)
                    {
                        var b = Regex.Match(header.Substring(colon + 1), @"^\s*(?:Apex\.System\.)?(\w+)\s*(,|where|$)");
                        if (b.Success && !sym.Bases.Contains(b.Groups[1].Value)) sym.Bases.Add(b.Groups[1].Value);
                    }

                    if (sym.IsEnum)
                    {
                        foreach (var part in m.Substring(open + 1, close - open - 1).Split(','))
                        {
                            var e = Regex.Replace(part, @"\[[^\]]*\]", "").Split('=')[0].Trim().TrimStart('@');
                            if (Regex.IsMatch(e, @"^\w+$")) { sym.Add(false, e, sym.Name, true); AddAny(rt.Fields, e, false); }
                        }
                    }
                    else ScanRuntime(m, open + 1, close, sym, false, rt);
                }

                i = close + 1;
                continue;
            }

            if (owner != null)
            {
                var line = m.Substring(i, lineEnd - i);
                if (owner.Kind == "interface" && !line.TrimStart().StartsWith("public")) line = "public " + line.TrimStart();
                var mm = RtMember.Match(line);
                if (mm.Success && !mm.Groups[3].Value.Contains("operator") && !mm.Groups[3].Value.Contains('=') && mm.Groups[3].Value.Trim() is not ("event" or "delegate"))
                {
                    var name = mm.Groups[4].Value;
                    var method = mm.Groups[5].Value == "(";
                    var isStatic = mm.Groups[2].Value.Contains("static") || mm.Groups[2].Value.Contains("const");
                    if (!(isStatic && method && line.Contains("(this ")))
                    {
                        owner.Add(method, name, MapType(mm.Groups[3].Value), isStatic);
                        AddAny(method ? rt.Methods : rt.Fields, name, method);
                    }
                }
            }

            i = lineEnd + 1;
        }
    }

    private static TypeSym Declare(RuntimeModel rt, TypeSym owner, string name, string kind, bool sobject)
    {
        var table = owner?.Nested ?? rt.Top;
        if (!table.TryGetValue(name, out var t)) table[name] = t = new TypeSym { Name = name, Kind = kind, Outer = owner, IsSObject = sobject };
        return t;
    }

    // ---------- Apex structure ----------

    private sealed class Decl
    {
        public TypeSym Sym;
        public Decl Outer;
        public int Start, NameAt, Open, Close;
        public List<int> Annotations = new();
        public readonly List<Mem> Members = new();
        public readonly List<Decl> Inner = new();
    }

    private sealed class Mem
    {
        public int Start, End, Paren = -1, ParenEnd = -1, Body = -1, BodyEnd = -1, NameAt = -1, TypeAt = -1, TypeEnd = -1, Assign = -1;
        public string Name, Type;
        public readonly List<(string Word, int At)> Mods = new();
        public List<int> Annotations = new();
        public readonly List<(string Name, int At, int From, int To)> Extra = new();
        public bool IsMethod => Paren >= 0;
        public bool IsCtor => IsMethod && Type == null;
        public bool IsProperty => !IsMethod && Body >= 0;
        public bool Has(string mod) => Mods.Any(x => Eq(x.Word, mod));
    }

    private static readonly Regex TypeHead = new(@"(?<![\w.])(class|interface|enum)\s+([A-Za-z_]\w*)", I);

    private static int SkipAnnotations(string m, int i, int end, List<int> found)
    {
        while (true)
        {
            i = SourceScanner.NextNonSpace(m, i);
            if (i >= end || m[i] != '@') return i;
            var stop = AnnotationEnd(m, i, out _, out _);
            if (stop < 0) return i;
            found?.Add(i);
            i = stop;
        }
    }

    private static int AnnotationEnd(string m, int at, out string name, out int args)
    {
        name = null;
        args = -1;
        var s = SourceScanner.NextNonSpace(m, at + 1);
        var e = s;
        while (e < m.Length && SourceScanner.IsIdent(m[e])) e++;
        if (e == s) return -1;
        name = m.Substring(s, e - s);
        var n = SourceScanner.NextNonSpace(m, e);
        if (n < m.Length && m[n] == '(')
        {
            var c = SourceScanner.FindClose(m, n);
            if (c < 0) return -1;
            args = n;
            return c + 1;
        }

        return e;
    }

    private static List<Decl> Scan(string m)
    {
        var all = new List<Decl>();
        ScanScope(m, 0, m.Length, null, all);
        return all;
    }

    private static void ScanScope(string m, int start, int end, Decl owner, List<Decl> all)
    {
        var i = start;
        while (i < end)
        {
            var ann = new List<int>();
            var s = SkipAnnotations(m, i, end, ann);
            if (s >= end) return;
            var mem = new Mem { Start = s, Annotations = ann };
            var j = s;
            var generic = 0;
            while (j < end)
            {
                var c = m[j];
                if (c == '@' && mem.Assign < 0 && mem.Paren < 0)
                {
                    var stop = AnnotationEnd(m, j, out _, out _);
                    if (stop > 0) { ann.Add(j); j = stop; continue; }
                }

                if (c is '(' or '[')
                {
                    var close = SourceScanner.FindClose(m, j);
                    if (close < 0) return;
                    if (c == '(' && mem.Assign < 0 && mem.Paren < 0) { mem.Paren = j; mem.ParenEnd = close; }
                    j = close + 1;
                    continue;
                }

                if (c == '=') { if (mem.Assign < 0) mem.Assign = j; }
                else if (c == ';') break;
                else if (c == '{')
                {
                    if (mem.Assign < 0) break;
                    var close = SourceScanner.FindClose(m, j);
                    if (close < 0) return;
                    j = close + 1;
                    continue;
                }
                else if (c == ',' && !mem.IsMethod && generic == 0) mem.Extra.Add((null, -1, j + 1, -1));
                else if (mem.Assign < 0 && c == '<') generic++;
                else if (mem.Assign < 0 && c == '>') generic--;
                j++;
            }

            if (j >= end) return;
            mem.End = j;
            var next = j + 1;
            if (m[j] == '{')
            {
                var close = SourceScanner.FindClose(m, j);
                if (close < 0) return;
                next = close + 1;
                var head = mem.IsMethod ? Match.Empty : TypeHead.Match(m.Substring(s, j - s));
                if (head.Success)
                {
                    var d = new Decl { Outer = owner, Start = s, NameAt = s + head.Groups[2].Index, Open = j, Close = close, Annotations = ann };
                    d.Sym = new TypeSym { Name = head.Groups[2].Value, Kind = head.Groups[1].Value.ToLowerInvariant(), User = true, Outer = owner?.Sym };
                    var rest = m.Substring(d.NameAt + d.Sym.Name.Length, j - d.NameAt - d.Sym.Name.Length);
                    foreach (var b in Regex.Split(rest, @"\b(?:extends|implements)\b|,", RegexOptions.IgnoreCase))
                    {
                        var bn = b.Trim();
                        if (bn.Length > 0 && Regex.IsMatch(bn, @"^[A-Za-z_][\w.\s]*(<.*>)?$", RegexOptions.Singleline)) d.Sym.Bases.Add(bn);
                    }

                    if (owner != null) { owner.Inner.Add(d); owner.Sym.Nested[d.Sym.Name] = d.Sym; }
                    all.Add(d);
                    if (d.Sym.IsEnum)
                    {
                        foreach (Match e in Regex.Matches(m.Substring(j + 1, close - j - 1), @"[A-Za-z_]\w*"))
                            d.Sym.Add(false, e.Value, d.Sym.Name, true);
                    }
                    else ScanScope(m, j + 1, close, d, all);
                    i = next;
                    continue;
                }

                mem.Body = j;
                mem.BodyEnd = close;
            }

            if (owner != null)
            {
                ParseMember(m, mem);
                if (mem.Name != null && !mem.IsCtor)
                {
                    var isStatic = mem.Has("static");
                    var added = owner.Sym.Add(mem.IsMethod, mem.Name, mem.Type, isStatic);
                    if (mem.IsMethod)
                    {
                        var ps = SourceScanner.SplitArgs(m.Substring(mem.Paren + 1, mem.ParenEnd - mem.Paren - 1), false);
                        var pm = ps.Count == 1 ? Regex.Match(ps[0], @"^(?:final\s+)?([\w.<>,\s]+?)\s+\w+$", RegexOptions.IgnoreCase) : Match.Empty;
                        if (pm.Success) (added.Overloads ??= new List<string>()).Add(pm.Groups[1].Value);
                    }
                    foreach (var x in mem.Extra) owner.Sym.Add(false, x.Name, mem.Type, isStatic);
                }

                owner.Members.Add(mem);
            }

            i = next;
        }
    }

    private static void ParseMember(string m, Mem mem)
    {
        var limit = mem.IsMethod ? mem.Paren : mem.Assign >= 0 ? mem.Assign : mem.Extra.Count > 0 ? mem.Extra[0].From - 1 : mem.End;
        var i = mem.Start;
        while (i < limit)
        {
            i = SourceScanner.NextNonSpace(m, i);
            if (i >= limit) break;
            if (m[i] == '@') { var stop = AnnotationEnd(m, i, out _, out _); if (stop < 0) return; i = stop; continue; }
            var e = i;
            while (e < limit && SourceScanner.IsIdent(m[e])) e++;
            var w = m.Substring(i, e - i);
            if (!Modifiers.Contains(w)) break;
            mem.Mods.Add((w, i));
            i = e;
        }

        var last = SourceScanner.PrevNonSpace(m, limit - 1);
        var first = last;
        while (first >= i && SourceScanner.IsIdent(m[first])) first--;
        var extras = mem.Extra.ToList();
        mem.Extra.Clear();
        if (first == last || last < i) return;
        mem.NameAt = first + 1;
        mem.Name = m.Substring(first + 1, last - first);
        if (i < mem.NameAt)
        {
            mem.TypeAt = i;
            mem.TypeEnd = SourceScanner.PrevNonSpace(m, first) + 1;
            mem.Type = m.Substring(i, mem.TypeEnd - i);
            if (!Regex.IsMatch(mem.Type, @"^[A-Za-z_][\w.<>\[\],\s]*$")) { mem.Name = null; return; }
        }
        else if (!mem.IsMethod) { mem.Name = null; return; }

        for (var k = 0; k < extras.Count; k++)
        {
            var to = k + 1 < extras.Count ? extras[k + 1].From - 1 : mem.End;
            var x = Regex.Match(m.Substring(extras[k].From, to - extras[k].From), @"^\s*([A-Za-z_]\w*)\s*(=|$)");
            if (x.Success) mem.Extra.Add((x.Groups[1].Value, extras[k].From + x.Groups[1].Index, extras[k].From + x.Length, to));
        }
    }

    // ---------- entry points ----------

    [ThreadStatic] private static World project;

    public static bool Active => project != null;

    public static void Begin(IEnumerable<string> sources, IEnumerable<CustomObject> custom, string ns)
    {
        project = null;
        if (Eq(ns, "Moxygen")) return;
        try
        {
            var w = new World();
            foreach (var c in custom ?? Enumerable.Empty<CustomObject>())
            {
                var t = new TypeSym { Name = c.Name, IsSObject = true, Open = true };
                t.Bases.Add("SObject");
                t.Add(false, "SObjectType", "SObjectType", true);
                foreach (var f in c.Fields)
                {
                    if (string.IsNullOrEmpty(f.Name) || Eq(f.Name, c.Name)) continue;
                    t.Add(false, f.Name, null, false);
                    if (!string.IsNullOrWhiteSpace(f.ReferenceTo) && f.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
                        t.Add(false, f.Name[..^3] + "__r", "SObject", false);
                }

                w.Top[c.Name] = t;
            }

            AddCatalogTypes(w);
            var decls = new List<(string, List<Decl>)>();
            foreach (var src in sources)
            {
                var m = SourceScanner.Mask(src, false);
                var d = Scan(m);
                if (d.Count == 0) continue;
                Register(w, d);
                decls.Add((m, d));
            }

            Finish(w, decls);
            project = w;
        }
        catch (Exception e) when ((e is ArgumentException or InvalidOperationException or IndexOutOfRangeException or NullReferenceException or KeyNotFoundException))
        {
            project = null;
        }
    }

    public static void End() => project = null;

    public static string Preprocess(string apex, string ns)
    {
        if (string.IsNullOrEmpty(apex) || Eq(ns, "Moxygen")) return apex;
        try
        {
            var m = SourceScanner.Mask(apex, false);
            var decls = Scan(m);
            if (decls.Count == 0) return apex;
            var w = project;
            if (w == null || !w.Top.TryGetValue(decls[0].Sym.Name, out var known) || !known.User)
            {
                var fresh = w ?? new World();
                Register(fresh, decls);
                Finish(fresh, new List<(string, List<Decl>)> { (m, decls) });
                w = fresh;
            }
            else Bind(decls[0], known);

            return new Resolver(apex, m, w).Run(decls);
        }
        catch (Exception e) when ((e is ArgumentException or InvalidOperationException or IndexOutOfRangeException or NullReferenceException or KeyNotFoundException))
        {
            return apex;
        }
    }

    // Finishes rewrites that cannot be spelled in Apex.
    public static string Postprocess(string code, string ns)
    {
        if (code == null || Eq(ns, "Moxygen") || !code.Contains("__", StringComparison.Ordinal)) return code;
        return Regex.Replace(code, @"(?<![\w.])Mx(Sys|SObj)__(\w+)", x => (x.Groups[1].Value == "Sys" ? "global::Apex.System." : "global::Apex.SObjects.") + x.Groups[2].Value);
    }

    private static void Bind(Decl d, TypeSym t)
    {
        d.Sym = t;
        foreach (var inner in d.Inner) if (t.Nested.TryGetValue(inner.Sym.Name, out var n)) Bind(inner, n);
    }

    private static void Register(World w, List<Decl> decls)
    {
        w.Top[decls[0].Sym.Name] = decls[0].Sym;
        foreach (var d in decls)
        {
            w.UserTypes.Add(d.Sym);
            foreach (var s in d.Sym.Methods.Values) AddAny(w.AnyMethod, s.Name, false);
            foreach (var s in d.Sym.Fields.Values) AddAny(w.AnyField, s.Name, false);
        }
    }

    private static bool HasAnnotation(string m, List<int> ann, string wanted) =>
        ann.Any(a => AnnotationEnd(m, a, out var n, out _) > 0 && Eq(n, wanted));

    private static void Finish(World w, List<(string Masked, List<Decl> Decls)> files)
    {
        foreach (var (m, decls) in files)
        {
            foreach (var d in decls)
            {
                // C# keeps one namespace for members and nested types.
                foreach (var inner in d.Inner)
                {
                    var n = inner.Sym.Name;
                    if (d.Sym.Fields.TryGetValue(n, out var f) && f.Name == n || d.Sym.Methods.TryGetValue(n, out var me) && me.Name == n)
                        inner.Sym.Emit = n + "_t";
                }

                if (d.Sym.IsEnum)
                {
                    foreach (var e in d.Sym.Fields.Values)
                    {
                        var label = d.Sym.Path + "." + e.Name;
                        w.EnumLabels[e.Name] = w.EnumLabels.TryGetValue(e.Name, out var old) && old != label ? null : label;
                    }
                }
            }
        }

        // The transpiler spells every unqualified Id as ID, including field declarations.
        foreach (var t in w.UserTypes)
            if (!t.IsEnum && t.Fields.TryGetValue("Id", out var id) && id.Name == "Id") { id.Emit = "ID"; w.UserIdField = true; }

        // Overrides and interface implementations must use the spelling of the declaration they implement.
        foreach (var t in w.UserTypes)
        {
            var chain = w.Chain(t).Skip(1).Reverse().ToList();
            if (chain.Count == 0) continue;
            foreach (var s in t.Methods.Values)
            {
                foreach (var b in chain)
                {
                    if (!b.Methods.TryGetValue(s.Name, out var bs)) continue;
                    if (bs.Runtime && (bs.Exact.Contains(s.Name) || char.IsUpper(bs.Name[0]))) break;
                    if (bs.Name != s.Name) s.Emit = bs.Name;
                    break;
                }
            }
        }
    }


    // ---------- tokens ----------

    private struct Tok
    {
        public int At, Len, Match;
        public string Text;
        public bool Id;
    }

    private static List<Tok> Tokenize(string m)
    {
        var toks = new List<Tok>(m.Length / 4);
        var stack = new Stack<int>();
        for (var i = 0; i < m.Length;)
        {
            var c = m[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }
            var s = i++;
            var id = false;
            if (char.IsLetter(c) || c == '_') { id = true; while (i < m.Length && SourceScanner.IsIdent(m[i])) i++; }
            else if (char.IsDigit(c)) { while (i < m.Length && (SourceScanner.IsIdent(m[i]) || m[i] == '.')) i++; }
            else if (c == '\u0001') { while (i < m.Length && (m[i] == '\u0001' || m[i] is '\n' or '\r')) i++; }
            else if (i < m.Length)
            {
                var two = m.Substring(s, 2);
                if (two is "=>" or "==" or "!=" or "<=" or ">=" or "&&" or "||" or "??" or "?." or "++" or "--" or "+=" or "-=" or "*=" or "/=")
                {
                    i++;
                    if (two is "==" or "!=" && i < m.Length && m[i] == '=') i++;
                }
            }

            var tok = new Tok { At = s, Len = i - s, Text = m.Substring(s, i - s), Id = id, Match = -1 };
            if (c is '(' or '[' or '{') stack.Push(toks.Count);
            else if (c is ')' or ']' or '}' && stack.Count > 0)
            {
                var o = stack.Pop();
                tok.Match = o;
                var ot = toks[o];
                ot.Match = toks.Count;
                toks[o] = ot;
            }

            toks.Add(tok);
        }

        return toks;
    }

    private struct Val
    {
        public TypeSym Type;
        public string Text;
        public bool IsType;
        public TypeSym Scope;
    }

    private sealed class Local
    {
        public string Name, Type;
        public int From, To, InitEnd = -1;
    }

    private sealed partial class Resolver
    {
        private readonly string src, m;
        private readonly World w;
        private readonly List<Tok> t;
        private readonly Dictionary<int, (int Len, string Text)> edits = new();
        private readonly Dictionary<int, Val> vals = new();
        private readonly Dictionary<int, int> byPos = new();
        private List<Local> locals = new();
        private TypeSym self;
        private bool inStatic;

        public Resolver(string src, string m, World w)
        {
            this.src = src;
            this.m = m;
            this.w = w;
            t = Tokenize(m);
            for (var i = 0; i < t.Count; i++) byPos[t[i].At] = i;
        }

        private string T(int i) => i >= 0 && i < t.Count ? t[i].Text : "";
        private bool Is(int i, string word) => Eq(T(i), word);
        private bool Id(int i) => i >= 0 && i < t.Count && t[i].Id;
        private bool Dot(int i) => T(i) is "." or "?.";
        private int Index(int pos) => byPos.TryGetValue(SourceScanner.NextNonSpace(m, pos), out var i) ? i : -1;
        private void Put(int i, string text) { if (text != null && text != t[i].Text) edits[t[i].At] = (t[i].Len, text); }
        private void Put(int from, int to, string text) => edits[from] = (to - from, text);
        private string Keep(int from, int to) => new string('\n', src.Substring(from, to - from).Count(c => c == '\n'));

        public string Run(List<Decl> decls)
        {
            foreach (var d in decls)
            {
                FixAnnotations(d.Annotations);
                Widen(d.Start, d.NameAt);
                Put(Index(d.NameAt), d.Sym.Out);
                self = d.Sym;
                var h = Index(d.NameAt) + 1;
                var open = Index(d.Open);
                while (h < open)
                {
                    if (Id(h) && !Is(h, "extends") && !Is(h, "implements")) h = TypeRef(h, d.Outer?.Sym ?? d.Sym, out _) + 1;
                    else h++;
                }

                QualifyHeaderTypes(d);
                foreach (var mem in d.Members) Member(d, mem);
            }

            var sb = new StringBuilder(src.Length);
            var pos = 0;
            foreach (var (at, e) in edits.OrderBy(e => e.Key))
            {
                if (at < pos) continue;
                sb.Append(src, pos, at - pos).Append(e.Text);
                pos = at + e.Len;
            }

            return sb.Append(src, pos, src.Length - pos).ToString();
        }

        private void FixAnnotations(List<int> ann)
        {
            foreach (var a in ann)
            {
                var stop = AnnotationEnd(m, a, out var name, out var args);
                var keep = Keep(a, stop);
                if (!Annotations.TryGetValue(name, out var canonical)) { Put(a, stop, keep); continue; }
                var text = "@" + canonical;
                if (args >= 0)
                {
                    var inner = src.Substring(args + 1, stop - args - 2).Trim();
                    if (canonical == "SuppressWarnings")
                    {
                        if (Regex.IsMatch(inner, @"^'(?:\\.|[^'\\])*'$")) text += "(" + inner + ")";
                        else if (Regex.IsMatch(inner, @"^'")) text += "('" + string.Join(",", Regex.Matches(inner, @"'((?:\\.|[^'\\])*)'").Select(x => x.Groups[1].Value)) + "')";
                    }
                    else if (canonical == "Future" && Regex.IsMatch(inner, @"^callout\s*=\s*(true|false)$", RegexOptions.IgnoreCase))
                        text += "(" + inner.ToLowerInvariant() + ")";
                }

                var original = src.Substring(a, stop - a);
                if (original != text) Put(a, stop, text + (text.Contains('\n') ? "" : keep));
            }
        }

        // @TestVisible opens protected members to test classes. Every protected member is widened, as private
        // members already are, so that overrides across the hierarchy keep one accessibility.
        private void Widen(int start, int end)
        {
            var i = Index(start);
            for (; i >= 0 && i < t.Count && t[i].At < end; i++)
            {
                if (T(i) == "(" && t[i].Match > 0) { i = t[i].Match; continue; }
                if (Is(i, "protected")) { Put(i, "public"); return; }
            }
        }

        private void Member(Decl d, Mem mem)
        {
            self = d.Sym;
            locals = new List<Local>();
            vals.Clear();
            inStatic = mem.Has("static");
            FixAnnotations(mem.Annotations);
            if (mem.Name != null)
            {
                Widen(mem.Start, mem.NameAt);
                if (mem.IsProperty)
                {
                    foreach (var (word, at) in mem.Mods) if (Eq(word, "final")) Put(at, at + word.Length, "");
                }

                if (mem.IsMethod && HasAnnotation(m, mem.Annotations, "Future"))
                {
                    foreach (var (word, at) in mem.Mods) if (Eq(word, "private") || Eq(word, "protected")) Put(at, at + word.Length, "public");
                    if (!mem.Mods.Any(x => Eq(x.Word, "private") || Eq(x.Word, "protected") || Eq(x.Word, "public") || Eq(x.Word, "global")))
                        edits[mem.Start - 1] = (1, src[mem.Start - 1] + "public ");
                }

                if (mem.Type != null) TypeRef(Index(mem.TypeAt), self, out _);
                var nameAt = Index(mem.NameAt);
                if (mem.IsCtor) Put(nameAt, d.Sym.Out);
                else Put(nameAt, w.Member(d.Sym, mem.Name, mem.IsMethod)?.For(mem.Name));
            }

            if (mem.IsMethod)
            {
                var p = Index(mem.Paren);
                var pe = t[p].Match;
                var scopeEnd = mem.Body >= 0 ? Index(mem.BodyEnd) : pe;
                var i = p + 1;
                while (i < pe)
                {
                    if (T(i) == "@") { i += 2; if (T(i) == "(" && t[i].Match > 0) i = t[i].Match + 1; continue; }
                    if (Is(i, "final")) { i++; continue; }
                    if (Id(i))
                    {
                        var e = TypeRef(i, self, out var type);
                        if (Id(e + 1)) { locals.Add(new Local { Name = T(e + 1), Type = type, From = e + 1, To = scopeEnd }); i = e + 2; continue; }
                        i = e + 1;
                        continue;
                    }

                    i++;
                }

                if (mem.Body >= 0) Body(Index(mem.Body) + 1, scopeEnd);
            }
            else if (mem.Body >= 0) Body(Index(mem.Body) + 1, Index(mem.BodyEnd));
            else
            {
                var stop = mem.Extra.Count > 0 ? Index(mem.Extra[0].At) - 1 : Index(mem.End);
                if (mem.Assign >= 0) Body(Index(mem.Assign) + 1, stop);
                foreach (var x in mem.Extra)
                {
                    var a = Index(x.From);
                    var b = Index(x.To);
                    if (a >= 0 && b > a) Body(a, b);
                }
            }
        }

        // ---------- types ----------

        // Index of the '>' closing a generic argument list that opens at i, or -1.
        private int GenericEnd(int i)
        {
            if (T(i) != "<") return -1;
            var depth = 0;
            for (var k = i; k < t.Count && k < i + 80; k++)
            {
                var s = t[k].Text;
                if (s == "<") depth++;
                else if (s == ">") { if (--depth == 0) return k; }
                else if (!(t[k].Id || s is "," or "." or "[" or "]")) return -1;
            }

            return -1;
        }

        private int TypeEnd(int i)
        {
            if (!Id(i)) return -1;
            while (T(i + 1) == "." && Id(i + 2)) i += 2;
            var g = GenericEnd(i + 1);
            if (g > 0) i = g;
            while (T(i + 1) == "[" && T(i + 2) == "]") i += 2;
            return i;
        }

        private static string Spell(TypeSym s, string use)
        {
            if (s.User) return s.Out;
            if (Eq(s.Name, use) && !s.IsSObject && s.Outer == null && (Primitives.Contains(s.Name) || s.Name is "ID" or "Date" or "Datetime" or "Time" or "Exception" or "Blob")) return use;
            return s.Out;
        }

        private int TypeRef(int i, TypeSym scope, out string text)
        {
            text = null;
            if (!Id(i)) return i;
            var sb = new StringBuilder();
            TypeSym cur;
            var hidden = false;
            if (T(i + 1) == "." && Id(i + 2) && Qualifier(i, scope, out var q, out var keep))
            {
                cur = q;
                if (keep) { Put(i, Eq(T(i), "System") ? "System" : "Schema"); sb.Append(Eq(T(i), "System") ? "System." : "Schema."); }
                else { Put(t[i].At, t[i + 2].At, ""); hidden = Hidden(q, scope); }
                i += 2;
            }
            else
            {
                cur = w.Lookup(T(i), scope);
                if (cur == null && BareSchemaType(T(i)) is { } bare) { Put(i, "Schema." + bare.Name); cur = bare; }
                var outer = T(i + 1) == "." && Id(i + 2) ? Unhidden(cur, T(i + 2), false) : null;
                if (outer != null) { cur = outer; hidden = true; }
            }

            if (hidden) { Put(i, Marker(cur)); sb.Append(cur.IsSObject ? "Schema." : "System.").Append(cur.Name); }
            else if (cur != null) { Put(i, Spell(cur, T(i))); sb.Append(cur.Path); }
            else sb.Append(T(i));
            while (T(i + 1) == "." && Id(i + 2))
            {
                i += 2;
                cur = cur == null ? null : w.NestedOf(cur, T(i));
                if (cur != null) Put(i, cur.Out);
                sb.Append('.').Append(cur?.Out ?? T(i));
            }

            var g = GenericEnd(i + 1);
            if (g > 0)
            {
                sb.Append('<');
                for (var k = i + 2; k < g; k++)
                {
                    if (Id(k)) { k = TypeRef(k, scope, out var a); sb.Append(a); }
                    else sb.Append(T(k));
                }

                sb.Append('>');
                i = g;
            }

            while (T(i + 1) == "[" && T(i + 2) == "]") { sb.Append("[]"); i += 2; }
            text = sb.ToString();
            return i;
        }

        private bool Hidden(TypeSym builtin, TypeSym scope) => !builtin.User && !Primitives.Contains(builtin.Name) && w.Lookup(builtin.Name, scope) is { User: true };

        // A variable spelled like the built-in type would capture the bare name in C#.
        private bool HiddenByVariable(TypeSym builtin, int i)
        {
            if (builtin.User || builtin.Outer != null || Primitives.Contains(builtin.Name) || T(i + 3) != "." || Is(i + 4, "class")) return false;
            var local = FindLocal(builtin.Name, i);
            if (local != null) return local.Name == builtin.Name && Of(local.Type).Type != builtin;
            var field = w.Member(self, builtin.Name, false, out var owner);
            for (var o = self?.Outer; field == null && o != null; o = o.Outer)
            {
                field = w.Member(o, builtin.Name, false, out owner);
                if (field is { Static: false }) field = null;
            }

            return field != null && field.For(builtin.Name) == builtin.Name && Result(owner, field, default, false).Type != builtin;
        }

        // A user type that hides a built-in one but lacks the nested type being named.
        private TypeSym Unhidden(TypeSym cur, string member, bool call)
        {
            if (cur == null || !cur.User || !Runtime.Value.Top.TryGetValue(cur.Name, out var rt) || rt.IsSObject) return null;
            if (w.Member(cur, member, call) != null || w.NestedOf(cur, member) != null || w.IsOpen(cur)) return null;
            return (!call && rt.Nested.ContainsKey(member)) || w.Member(rt, member, call) is { Static: true } ? rt : null;
        }

        private static string Marker(TypeSym t) => (t.IsSObject ? "MxSObj__" : "MxSys__") + t.Name;

        // Decides whether System.X or Schema.X names a type and whether the qualifier stays.
        private bool Qualifier(int i, TypeSym scope, out TypeSym target, out bool keep)
        {
            target = null;
            keep = false;
            var name = T(i + 2);
            if (Eq(T(i), "System"))
            {
                if (w.SystemClass.Nested.TryGetValue(name, out target)) { keep = true; return true; }
                if (!Runtime.Value.Top.TryGetValue(name, out target) || target.IsSObject || name.Length == 0 || target.Name == "System") { target = null; return false; }
                return true;
            }

            if (Eq(T(i), "Schema"))
            {
                target = w.SchemaMember(name);
                if (target == null) return false;
                keep = target.Outer == w.SchemaClass;
                return true;
            }

            return false;
        }

        // ---------- expressions ----------

        private Val Of(string type) => new() { Text = type, Type = w.Find(type, self) };

        private static List<string> Args(string type)
        {
            var g = type?.IndexOf('<') ?? -1;
            if (g < 0) return type != null && type.EndsWith("[]") ? new List<string> { type[..^2] } : new List<string>();
            var close = type.LastIndexOf('>');
            return close > g ? SourceScanner.SplitArgs(type.Substring(g + 1, close - g - 1), false) : new List<string>();
        }

        private Val In(string type, TypeSym scope) => scope == null ? Of(type) : new() { Text = type, Type = w.Find(type, scope), Scope = scope };

        private Val Element(Val v)
        {
            var a = Args(v.Text);
            return a.Count == 1 ? In(a[0], v.Scope) : default;
        }

        private Val Result(TypeSym owner, Sym s, Val recv, bool call)
        {
            if (s == null) return default;
            if (call && s.Runtime && recv.Type != null && recv.Type.Name is "List" or "Map" or "Iterator" or "Iterable")
            {
                var a = Args(recv.Text);
                if (a.Count == 1 && Eq(s.Name, "get") || a.Count == 1 && Eq(s.Name, "remove") && recv.Type.Name == "List" || a.Count == 1 && Eq(s.Name, "next")) return In(a[0], recv.Scope);
                if (a.Count == 2 && Eq(s.Name, "get")) return In(a[1], recv.Scope);
                if (a.Count == 2 && Eq(s.Name, "values")) return In("List<" + a[1] + ">", recv.Scope);
                if (a.Count == 2 && Eq(s.Name, "keySet")) return Of("Set<" + a[0] + ">");
                if (Eq(s.Name, "clone") || Eq(s.Name, "deepClone")) return recv;
                if (a.Count == 1 && Eq(s.Name, "iterator")) return In("Iterator<" + a[0] + ">", recv.Scope);
            }

            if (owner != null && owner.IsEnum && !call) return new Val { Type = owner, Text = owner.Path };
            if (s.Type == null || s.Type == "void" || s.Type.Length == 1) return default;
            return new Val { Text = s.Type, Type = w.Find(s.Type, owner != null && owner.User ? owner : null), Scope = owner != null && owner.User ? owner : null };
        }

        private Local FindLocal(string name, int at)
        {
            for (var k = locals.Count - 1; k >= 0; k--)
            {
                var l = locals[k];
                if (l.From < at && at <= l.To && Eq(l.Name, name)) return l;
            }

            return null;
        }

        private int BlockEnd(int i, int limit)
        {
            for (var k = i; k < limit; k++)
            {
                if (T(k) is "(" or "[" or "{" && t[k].Match > k) { k = t[k].Match; continue; }
                if (T(k) == "}") return k;
                if (T(k) is ")" or "]")
                {
                    // for/catch headers scope over the following statement.
                    if (T(k + 1) == "{" && t[k + 1].Match > 0) return t[k + 1].Match;
                    var e = k + 1;
                    while (e < limit && T(e) != ";") { if (t[e].Match > e) e = t[e].Match; e++; }
                    return e;
                }
            }

            return limit;
        }

        private bool StartsStatement(int i) =>
            T(i - 1) is ";" or "{" or "}" or "(" or ")" or ":" || Is(i - 1, "final") || Is(i - 1, "else") || Is(i - 1, "do");

        private readonly Dictionary<int, TypeSym> switches = new();

        private void Body(int from, int to)
        {
            var i = from;
            while (i < to)
            {
                var s = T(i);
                if (s == "[" && t[i].Match > i && (Is(i + 1, "select") || Is(i + 1, "find"))) { Query(i + 1, t[i].Match); RecaseQueryField(i + 1, t[i].Match); i = t[i].Match + 1; continue; }
                if (s == ")" && t[i].Match >= 0 && vals.TryGetValue(t[i].Match, out var pv)) vals[i] = pv;
                if (s == "]" && t[i].Match > 0 && vals.TryGetValue(t[i].Match - 1, out var av)) vals[i] = Element(av);
                if (!t[i].Id) { i++; continue; }

                if (Dot(i - 1)) { i = Access(i); continue; }
                i = Simple(i, to);
            }

            RewriteComparisons(from, to);
        }

        private void Query(int from, int to)
        {
            for (var i = from; i < to; i++)
            {
                if (T(i) != ":") continue;
                var e = i + 1;
                if (T(e) == "(" && t[e].Match > e) { Body(e + 1, t[e].Match); i = t[e].Match; continue; }
                while (e < to && (Id(e) || Dot(e) || T(e) is "(" or "["))
                {
                    if (T(e) is "(" or "[") { if (t[e].Match < 0) break; e = t[e].Match + 1; continue; }
                    if (Id(e) && Id(e - 1)) break;
                    e++;
                }

                Body(i + 1, e);
                i = e - 1;
            }
        }

        private int Simple(int i, int to)
        {
            var s = T(i);
            var next = T(i + 1);

            if (Eq(s, "new") && Id(i + 1))
            {
                var e = TypeRef(i + 1, self, out var type);
                var v = Of(type);
                if (T(e + 1) == "(" && t[e + 1].Match > 0)
                {
                    vals[e + 1] = v;
                    if (v.Type != null && (v.Type.IsSObject || v.Type.Name == "SObject")) NamedArgs(e + 1, v.Type);
                    return e + 2;
                }

                if (T(e + 1) == "[" && t[e + 1].Match > 0) vals[t[e + 1].Match] = Of("List<" + type + ">");
                return e + 1;
            }

            if (Eq(s, "instanceof")) return TypeRef(i + 1, self, out _) + 1;

            if (Eq(s, "switch") && Is(i + 1, "on"))
            {
                var b = i + 2;
                while (b < to && T(b) != "{") { if (t[b].Match > b) b = t[b].Match; b++; }
                if (b >= to) return i + 2;
                Body(i + 2, b);
                var subject = b - 1;
                while (T(subject) == ")" && t[subject].Match >= i + 2 && (t[subject].Match == i + 2 || T(t[subject].Match - 1) == "(" && t[t[subject].Match - 1].Match == subject + 1)) subject--;
                vals.TryGetValue(subject, out var sv);
                switches[b] = sv.Type ?? InferEnum(b);
                return b;
            }

            if (Eq(s, "when") && T(i - 1) is "{" or "}") return When(i, to);

            if (Eq(s, "this") || Eq(s, "super"))
            {
                vals[i] = Eq(s, "this") ? new Val { Type = self, Text = self.Path } : new Val { Type = w.Chain(self).Skip(1).FirstOrDefault(), Text = "" };
                return i + 1;
            }

            if (Keywords.Contains(s) && !(Eq(s, "trigger") && Dot(i + 1)))
            {
                if (s.ToLowerInvariant() is "true" or "false" or "null") Put(i, s.ToLowerInvariant());
                return i + 1;
            }
            if (namedArgs.Contains(i)) return i + 1;

            // Local declaration.
            if (StartsStatement(i) && !Is(i, "final"))
            {
                var e = TypeEnd(i);
                if (e > 0 && Id(e + 1) && !Keywords.Contains(T(e + 1)) || e > 0 && Id(e + 1) && Is(e + 1, "trigger"))
                {
                    var after = T(e + 2);
                    var inParens = T(i - 1) == "(" && !Is(i - 2, "catch") && !Is(i - 2, "for");
                    if ((after is "=" or ";" or ":" or "," || after == ")" && Is(i - 2, "catch")) && !inParens && !(after == ":" && T(i - 1) != "(" && !Is(i - 1, "final")))
                    {
                        TypeRef(i, self, out var type);
                        var end = BlockEnd(e + 1, to);
                        var decl = new Local { Name = T(e + 1), Type = type, From = e + 1, To = end };
                        locals.Add(decl);
                        if (after is "=" or ":")
                        {
                            var k = e + 3;
                            while (k < to && T(k) is not (";" or "," or ")")) { if (t[k].Match > k) k = t[k].Match; k++; }
                            decl.InitEnd = k;
                        }
                        if (after is "=" or ",")
                        {
                            for (var k = e + 2; k < to && T(k) != ";"; k++)
                            {
                                if (t[k].Match > k) { k = t[k].Match; continue; }
                                if (T(k) == ")" ) break;
                                if (T(k) == "," && Id(k + 1) && T(k + 2) is "=" or "," or ";")
                                    locals.Add(new Local { Name = T(k + 1), Type = type, From = k + 1, To = end });
                            }
                        }

                        return e + 2;
                    }
                }
            }

            // Cast.
            if (T(i - 1) == "(" && !(Id(i - 2) && !StatementWords.Contains(T(i - 2))) && T(i - 2) is not (")" or "]" or ">"))
            {
                var e = TypeEnd(i);
                if (T(e + 1) == ")")
                {
                    var f = T(e + 2);
                    var operand = Id(e + 2) ? !Is(e + 2, "instanceof") : f is "(" or "[" || f.StartsWith('\u0001') || f.Length > 0 && char.IsDigit(f[0]);
                    if (operand || e > i && T(e) is ">" or "]")
                    {
                        TypeRef(i, self, out var type);
                        vals[i - 1] = Of(type);
                        // `((Foo) x).member` reads a member of Foo.
                        if (T(i - 2) == "(" && t[i - 2].Match > i && Dot(t[i - 2].Match + 1) && !(Id(i - 3) && !StatementWords.Contains(T(i - 3))) &&
                            T(i - 3) is not (")" or "]") && !vals.ContainsKey(i - 2) && Of(type).Type is { User: true })
                            vals[i - 2] = Of(type);
                        casts.Add(e + 2);
                        return e + 2;
                    }
                }
            }

            if (next == "." && Is(i + 2, "class") && w.Lookup(s, self) != null) return TypeHeadUse(i);

            if (next == "(")
            {
                var sym = w.Member(self, s, true, out var owner);
                // Inner classes can call static methods of the enclosing class.
                for (var o = self.Outer; sym == null && o != null; o = o.Outer) sym = w.Member(o, s, true, out owner);
                if (sym != null && FindLocal(s, i) is { } shadow && shadow.Name == sym.For(s) && !Keywords.Contains(s))
                    Put(i, (sym.Static || inStatic ? owner.Path : "this") + "." + sym.For(s));
                else if (sym != null) Put(i, sym.For(s));
                if (sym != null) { vals[i + 1] = Result(owner, sym, default, true); PickIterableOverload(i + 1, owner, s); }
                else if (w.IsOpen(self) && w.AnyMethod.TryGetValue(s, out var any)) Put(i, any.For(s));
                return i + 2;
            }

            var local = FindLocal(s, i);
            // In Apex the initializer of a local still sees the outer field of the same name.
            if (local != null && i < local.InitEnd)
            {
                var outerField = w.Member(self, s, false, out var holder);
                for (var o = self.Outer; outerField == null && o != null; o = o.Outer)
                {
                    var inherited = w.Member(o, s, false, out holder);
                    if (inherited is { Static: true }) outerField = inherited;
                }

                if (outerField != null && (outerField.Static || !inStatic))
                {
                    Put(i, (outerField.Static ? holder.Path : "this") + "." + outerField.For(s));
                    vals[i] = Result(holder, outerField, default, false);
                    return i + 1;
                }

                if (outerField == null && T(i + 1) == "." && w.Lookup(s, self) != null) local = null;
            }

            if (local != null && T(i + 1) == "." && PrefersType(s, local.Name, Of(local.Type).Type, i)) local = null;
            if (local != null) { Put(i, local.Name); vals[i] = Of(local.Type); return i + 1; }

            var field = w.Member(self, s, false, out var fo);
            if (field != null && field.Static && fo != self && field.Name != s && self.Outer != null
                && self.Outer.Fields.TryGetValue(s, out var enclosing) && enclosing.Static && enclosing.Name == s)
            {
                Put(i, self.Outer.Path + "." + enclosing.For(s));
                vals[i] = Result(self.Outer, enclosing, default, false);
                return i + 1;
            }

            if (field != null)
            {
                // A static use of an instance field's name can only mean the type of that name.
                var shadowed = T(i + 1) == "." && (!field.Static && inStatic || PrefersType(s, field.Name, Result(fo, field, default, false).Type, i)) ? w.Lookup(s, self) : null;
                if (shadowed == null) { Put(i, field.For(s)); vals[i] = Result(fo, field, default, false); return i + 1; }
            }

            // Inner classes see static fields of the enclosing class before a type of the same name.
            if (field == null && self.Outer != null && T(i + 1) == "." && w.Lookup(s, self) is { } clash)
            {
                for (var o = self.Outer; o != null; o = o.Outer)
                {
                    var outerStatic = w.Member(o, s, false, out var holder);
                    if (outerStatic == null) continue;
                    if (outerStatic.Static && holder.User && clash.Name != s && !PrefersType(s, outerStatic.Name, Result(holder, outerStatic, default, false).Type, i))
                    {
                        Put(i, outerStatic.For(s));
                        vals[i] = Result(holder, outerStatic, default, false);
                        return i + 1;
                    }
                    break;
                }
            }

            if (T(i + 1) == ".") return TypeHeadUse(i);
            return i + 1;
        }

        // A variable normally hides a type of the same name. The type wins when only it has the member,
        // or when the spelling used is exactly the type's and not the variable's.
        private bool PrefersType(string use, string variable, TypeSym varType, int i)
        {
            if (!Id(i + 2)) return false;
            var type = w.Lookup(use, self);
            if (type == null) return false;
            var member = T(i + 2);
            var call = T(i + 3) == "(";
            var exact = use == type.Name && use != variable;
            if (varType == type)
            {
                if (!exact || type.User) return exact;
                // An instance method such as getDescribe() can only be meant for the variable.
                if (call && type.Name == "SObjectType" && w.Member(type, member, true) is { Static: false }) return false;
                // A field token is never assigned to an Id field or passed where an Id is expected.
                if (!call && type.IsSObject && Eq(member, "Id") && T(i + 3) is "," or ")" or ";")
                {
                    if (T(i - 1) == "=" && namedArgs.Contains(i - 2) && T(i - 2).EndsWith("Id", StringComparison.OrdinalIgnoreCase)) return false;
                    if (T(i - 1) == "(" && Is(i - 2, "calculatePermissionSetGroup")) return false;
                }

                return true;
            }
            var onVar = varType == null ? null : w.Member(varType, member, call);
            if (onVar != null && !onVar.Static) return false;
            var onType = w.Member(type, member, call);
            if (onType != null && onType.Static || !call && w.NestedOf(type, member) != null) return varType != null || exact;
            if (type.Name == "SObjectType" && !call && w.Top.ContainsKey(member)) return varType != null || exact;
            if (type.IsSObject && !call) return exact || varType != null && !varType.IsSObject && varType.Name != "SObject" && !w.IsOpen(varType);
            return exact && (varType == null || !w.IsOpen(varType));
        }

        private readonly HashSet<int> namedArgs = new();

        // QueueSobject.SobjectType and similar fields differ only by case from the static SObjectType.
        private static string InstanceName(TypeSym type, Sym f, string use) =>
            type.IsSObject && Eq(f.Name, "SObjectType") && f.Exact.Contains("SobjectType") ? "SobjectType" : f.For(use);

        private void NamedArgs(int open, TypeSym type)
        {
            var close = t[open].Match;
            for (var k = open + 1; k < close; k++)
            {
                if (Id(k) && T(k + 1) == "=" && T(k - 1) is "(" or ",")
                {
                    namedArgs.Add(k);
                    var f = w.Member(type, T(k), false);
                    if (f != null) Put(k, Eq(f.Name, "Id") ? "Id" : InstanceName(type, f, T(k)));
                }

                if (t[k].Match > k) k = t[k].Match;
            }
        }

        private int When(int i, int to)
        {
            var b = i + 1;
            while (b < to && T(b) != "{") b++;
            if (b >= to) return i + 1;
            TypeSym en = null;
            for (var k = i - 1; k >= 0; k--)
            {
                if (T(k) == "}" && t[k].Match >= 0) { k = t[k].Match; continue; }
                if (T(k) == "{") { switches.TryGetValue(k, out en); break; }
            }

            if (b == i + 2 && Is(i + 1, "else")) return b;
            if (b == i + 3 && Id(i + 1) && Id(i + 2) || b > i + 3 && Id(b - 1) && TypeEnd(i + 1) == b - 2)
            {
                TypeRef(i + 1, self, out var type);
                locals.Add(new Local { Name = T(b - 1), Type = type, From = b - 1, To = t[b].Match });
                return b;
            }

            for (var k = i + 1; k < b; k++)
            {
                if (!Id(k) || T(k + 1) is not ("," or "{") || !(k == i + 1 || T(k - 1) == ",")) continue;
                if (en != null && en.IsEnum)
                {
                    if (en.Fields.TryGetValue(T(k), out var e)) Put(k, EnumPath(en) + "." + e.Name);
                }
                else if ((en == null || en.Name == "Object") && w.EnumLabels.TryGetValue(T(k), out var label) && label != null) Put(k, label);
            }

            return b;
        }

        // Picks the one enum that declares every bare label of a switch whose subject type is unknown.
        private TypeSym InferEnum(int open)
        {
            var close = t[open].Match;
            var labels = new List<string>();
            for (var k = open + 1; k < close; k++)
            {
                if (t[k].Match > k) { k = t[k].Match; continue; }
                if (!Is(k, "when") || T(k - 1) is not ("{" or "}")) continue;
                for (k++; k < close && T(k) != "{"; k++)
                {
                    if (Is(k, "else")) continue;
                    if (!Id(k) && T(k) != "," || Id(k) && T(k + 1) is not ("," or "{")) return null;
                    if (Id(k)) labels.Add(T(k));
                }

                k--;
            }

            if (labels.Count == 0) return null;
            bool Fits(TypeSym x) => x.IsEnum && labels.All(l => x.Fields.ContainsKey(l));
            var hits = w.UserTypes.Where(Fits).ToList();
            if (hits.Count == 0) hits = Runtime.Value.Top.Values.Where(x => x.Name != "AsyncJobKind" && Fits(x)).ToList();
            if (hits.Count == 0) hits = Runtime.Value.Top.Values.Where(x => !x.IsSObject).SelectMany(x => x.Nested.Values).Where(Fits).Distinct().ToList();
            return hits.Count == 1 ? hits[0] : null;
        }

        private string EnumPath(TypeSym en)
        {
            if (en.Outer == w.SystemClass) return "System." + en.Name;
            return en.Outer != null && w.Lookup(en.Name, self) == en ? en.Out : en.Path;
        }

        private int TypeHeadUse(int i)
        {
            var s = T(i);
            var member = T(i + 2);
            var call = T(i + 3) == "(";

            if (Eq(s, "System") && Id(i + 2) && !(w.Top.TryGetValue("System", out var us) && us.User))
            {
                Put(i, "System");
                if (!call && Is(i + 2, "System") && T(i + 3) == "." && T(i + 5) == "(" && w.SystemClass.Methods.ContainsKey(T(i + 4)))
                {
                    Put(t[i].At, t[i + 2].At, "");
                    return TypeHeadUse(i + 2);
                }
                if (call)
                {
                    if (w.SystemClass.Methods.TryGetValue(member, out var sm)) { Put(i + 2, sm.For(member)); vals[i + 3] = Result(w.SystemClass, sm, default, true); return i + 4; }
                    return i + 3;
                }

                if (Qualifier(i, self, out var q, out var keep))
                {
                    if (!keep) Put(t[i].At, t[i + 2].At, "");
                    if (!keep && (Hidden(q, self) || HiddenByVariable(q, i))) return UseHidden(i + 2, q);
                    return UseType(i + 2, q);
                }

                return i + 3;
            }

            if (Eq(s, "Schema") && Id(i + 2) && !(w.Top.TryGetValue("Schema", out var sc) && sc.User))
            {
                Put(i, "Schema");
                if (call)
                {
                    if (w.SchemaClass.Methods.TryGetValue(member, out var sm)) { Put(i + 2, sm.For(member)); vals[i + 3] = Result(w.SchemaClass, sm, default, true); return i + 4; }
                    return i + 3;
                }

                if (Qualifier(i, self, out var q, out var keep))
                {
                    if (!keep) Put(t[i].At, t[i + 2].At, "");
                    if (!keep && (Hidden(q, self) || HiddenByVariable(q, i))) return UseHidden(i + 2, q);
                    return UseType(i + 2, q);
                }

                return i + 3;
            }

            var type = w.Lookup(s, self);
            if (type == null) return i + 1;
            var outer = Id(i + 2) ? Unhidden(type, member, call) : null;
            if (outer != null) return UseHidden(i, outer);
            if (!type.User && type.Name != s && !call && !Dot(i + 3) && !Eq(member, "class") && w.Member(type, member, false) == null && !type.IsSObject && type.Name is not ("Label" or "Page" or "SObjectType"))
                return i + 1;
            return UseType(i, type);
        }

        private int UseHidden(int i, TypeSym type)
        {
            Put(i, Marker(type));
            vals[i] = new Val { Type = type, Text = type.Path, IsType = true };
            return i + 1;
        }

        private int UseType(int i, TypeSym type)
        {
            var use = T(i);
            if (type.User) Put(i, type.Out);
            else if (use != type.Name && !(type.Name == "ID" && use == "Id")) Put(i, type.Name);
            vals[i] = new Val { Type = type, Text = type.Path, IsType = true };

            if (type.Name == "AggregateResult" && !type.User && Is(i + 2, "SObjectType") && T(i + 3) != "(")
            {
                edits.Remove(t[i].At);
                Put(t[i].At, t[i + 2].At + t[i + 2].Len, "SchemaCatalog.GetType('AggregateResult')");
                vals[i + 2] = Of("SObjectType");
                return i + 3;
            }

            if (type.Name == "SObjectType" && !type.User && Id(i + 2) && T(i + 3) != "(")
            {
                var obj = w.Top.GetValueOrDefault(T(i + 2));
                if (obj != null) Put(i + 2, obj.Name);
                vals[i + 2] = new Val { Type = type, Text = type.Name };
                return i + 3;
            }

            if (type.IsSObject && T(i + 1) == "." && Id(i + 2) && T(i + 3) != "(")
            {
                var f = T(i + 2);
                if (Eq(f, "SObjectType"))
                {
                    Put(i + 2, "SObjectType");
                    var sot = Runtime.Value.Top.GetValueOrDefault("SObjectType");
                    vals[i + 2] = new Val { Type = sot, Text = "SObjectType" };
                    if (T(i + 3) == "." && Is(i + 4, "fields") && T(i + 5) == "." && Id(i + 6) && T(i + 7) != "(")
                    {
                        edits.Remove(t[i].At);
                        edits.Remove(t[i + 2].At);
                        var token = $"SchemaCatalog.GetType('{type.Name}').getDescribe().fields.getMap().get('{T(i + 6)}')";
                        Put(t[i].At, t[i + 6].At + t[i + 6].Len, token);
                        vals[i + 6] = Of("SObjectField");
                        return i + 7;
                    }

                    return i + 3;
                }

                if (RowCause(i, type) is var rc and > 0) return rc;
                if (!Eq(f, "class"))
                {
                    if (!(StandardTokens.Contains(type.Name) || CatalogSchemaSupport.IsGenerated(type.Name) || TokenRx.IsMatch(type.Name)))
                    {
                        edits.Remove(t[i].At);
                        Put(t[i].At, t[i + 2].At + t[i + 2].Len, $"SchemaCatalog.GetType('{type.Name}').getDescribe().fields.getMap().get('{f}')");
                    }
                    else
                    {
                        var fs = w.Member(type, f, false);
                        if (fs != null && !Eq(f, "id")) Put(i + 2, fs.For(f));
                    }

                    vals[i + 2] = Of("SObjectField");
                    return i + 3;
                }
            }

            return i + 1;
        }

        private readonly HashSet<int> casts = new();

        private int ChainStart(int k)
        {
            while (k >= 0)
            {
                if (T(k) is ")" or "]")
                {
                    var o = t[k].Match;
                    if (o < 0) return -1;
                    if (Id(o - 1) && !Keywords.Contains(T(o - 1)) || T(o - 1) is ")" or "]") { k = o - 1; continue; }
                    if (T(o - 1) == ">") return -1;
                    k = o;
                    break;
                }

                if (!Id(k)) return -1;
                if (T(k - 1) == "?." ) return -1;
                if (T(k - 1) == ".") { k -= 2; continue; }
                break;
            }

            return k < 0 || Is(k - 1, "new") || Is(k, "super") ? -1 : k;
        }

        private bool UnknownNamespace(int i)
        {
            var k = i;
            while (Dot(k - 1) && Id(k - 2)) k -= 2;
            return k < i && !Dot(k - 1) && !vals.ContainsKey(k) && char.IsUpper(T(k)[0]);
        }

        private int Access(int i)
        {
            var s = T(i);
            var call = T(i + 1) == "(";
            var known = vals.TryGetValue(i - 2, out var recv) && recv.Type != null;
            if (Eq(s, "class") && !call) { vals[i] = Of("Type"); return i + 1; }
            var slot = call ? i + 1 : i;
            var after = call ? i + 2 : i + 1;

            if (known)
            {
                var type = recv.Type;
                if (type.IsEnum)
                {
                    if (call) { if (Eq(s, "values")) Put(i, "values"); else if (Eq(s, "valueOf")) Put(i, "valueOf"); }
                    else if (type.Fields.TryGetValue(s, out var e)) { Put(i, e.For(s)); vals[i] = new Val { Type = type, Text = type.Path }; }
                    return after;
                }

                if (recv.IsType && !call)
                {
                    var n = w.NestedOf(type, s);
                    var f0 = w.Member(type, s, false);
                    if (n != null && (f0 == null || !f0.Static || f0.Name != s && n.Name == s)) return UseType(i, n);
                }

                if (call && recv.IsType && type.IsSObject && type.Name.Contains("__") && Eq(s, "getSObjectType") && T(i + 2) == ")")
                {
                    Put(t[i].At, t[i + 2].At + 1, "SObjectType");
                    vals[i + 2] = Of("SObjectType");
                    return i + 3;
                }

                if (call && !recv.IsType && type.IsSObject && Eq(s, "getSObjectType") && T(i + 2) == ")" && T(i - 1) == ".")
                {
                    var from = ChainStart(i - 2);
                    if (from >= 0 && !casts.Contains(from))
                    {
                        var at = t[from].At;
                        var prefix = edits.TryGetValue(at, out var prior) ? prior : (0, "");
                        edits[at] = (prefix.Item1, "((SObject)" + prefix.Item2);
                        Put(t[i - 1].At, t[i + 2].At + 1, ").getSObjectType()");
                        vals[i + 2] = Of("SObjectType");
                        return i + 3;
                    }
                }

                var sym = w.Member(type, s, call, out var owner);
                if (sym != null)
                {
                    Put(i, call || recv.IsType ? sym.For(s) : InstanceName(type, sym, s));
                    vals[slot] = Result(owner, sym, recv, call);
                    if (call) PickIterableOverload(i + 1, owner, s);
                    return after;
                }

                if (call && Runtime.Value.Extensions.TryGetValue(s, out var ext)) { Put(i, ext.For(s)); return after; }
                if (!type.User || !w.IsOpen(type)) return after;
            }

            if (!known && !call && UnknownNamespace(i)) return after;
            if (!call && Eq(s, "id") && w.UserIdField) { Put(i, "ID"); return after; }
            if ((call ? w.AnyMethod : w.AnyField).TryGetValue(s, out var any)) Put(i, any.For(s));
            return after;
        }
    }
}
