using System.Text;
using System.Text.RegularExpressions;
using ApexSharp.ApexParser;
using ApexSharp.ApexParser.Parser;
using ApexSharp.ApexParser.Syntax;
using ApexSharp.ApexParser.Toolbox;
using ApexSharp.ApexToCSharp;
using ApexSharp.ApexToCSharp.Visitors;

namespace MoxygenSharp.Transpiler;

// Syntax and class-structure rules for real-world Apex: nested SObject constructors, map
// initializers, equality operands, keyword identifiers, properties, constructors, overrides
// and interface implementations. Moxygen's own sources keep their legacy behavior.
internal static partial class ClassStructureSupport
{
    private const string Rt = "global::Apex.System.";
    private const string EnumPrefix = "mxenum_";
    private const string TypeSuffix = "_type";
    private const string KeywordSuffix = "_kw";
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static bool Enabled(string ns) => !string.Equals(ns, "Moxygen", StringComparison.OrdinalIgnoreCase);

    [ThreadStatic] private static Project current;
    [ThreadStatic] private static HashSet<string> privateVirtuals;
    [ThreadStatic] private static bool active;

    public static bool Active => active;

    // ---------- text helpers ----------

    private static string Apply(string text, List<(int, int, string)> edits)
    {
        if (edits.Count == 0) return text;
        var sb = new StringBuilder(text.Length + 64);
        var at = 0;
        foreach (var e in edits.Select((e, i) => (e, i)).OrderBy(x => x.e.Item1).ThenBy(x => x.e.Item2).ThenBy(x => x.i).Select(x => x.e))
        {
            if (e.Item1 < at) continue;
            sb.Append(text, at, e.Item1 - at).Append(e.Item3);
            at = e.Item1 + e.Item2;
        }

        return sb.Append(text, at, text.Length - at).ToString();
    }

    private static char At(string m, int i) => i >= 0 && i < m.Length ? m[i] : '\0';
    private static int Next(string m, int i) => SourceScanner.NextNonSpace(m, i);
    private static int Prev(string m, int i) => SourceScanner.PrevNonSpace(m, i);
    private static bool Id(char c) => SourceScanner.IsIdent(c);

    private static string WordBefore(string m, int i)
    {
        var end = Prev(m, i - 1);
        var s = end;
        while (s >= 0 && Id(m[s])) s--;
        return m.Substring(s + 1, end - s);
    }

    private static string WordAt(string m, int i)
    {
        var e = i;
        while (e < m.Length && Id(m[e])) e++;
        return i >= m.Length ? "" : m.Substring(i, e - i);
    }

    private static int FindOpen(string m, int close)
    {
        var depth = 0;
        for (var i = close; i >= 0; i--)
        {
            if (m[i] is ')' or ']' or '}') depth++;
            else if (m[i] is '(' or '[' or '{' && --depth == 0) return i;
        }

        return -1;
    }

    // Splits [start, end) on top-level commas, keeping generic argument lists together.
    private static List<(int Start, int End)> Split(string m, int start, int end, bool allGeneric = false)
    {
        var parts = new List<(int, int)>();
        var from = start;
        for (var i = start; i < end; i++)
        {
            var c = m[i];
            if (c is '(' or '[' or '{')
            {
                var close = SourceScanner.FindClose(m, i);
                if (close < 0 || close >= end) break;
                i = close;
            }
            else if (c == '<')
            {
                var close = allGeneric ? GenericClose(m, i) : GenericSpan.End(m, i);
                if (close > i && close < end) i = close;
            }
            else if (c == ',')
            {
                parts.Add((from, i));
                from = i + 1;
            }
        }

        parts.Add((from, end));
        return parts;
    }

    private static int GenericClose(string m, int open)
    {
        var depth = 0;
        for (var i = open; i < m.Length; i++)
        {
            var c = m[i];
            if (c == '<') depth++;
            else if (c == '>') { if (--depth == 0) return i; }
            else if (!(Id(c) || char.IsWhiteSpace(c) || c is '.' or ',' or '?' or '[' or ']' or ':' or '@')) return -1;
        }

        return -1;
    }

    private static int GenericOpen(string m, int close)
    {
        var depth = 0;
        for (var i = close; i >= 0; i--)
        {
            var c = m[i];
            if (c == '>') depth++;
            else if (c == '<') { if (--depth == 0) return i; }
            else if (!(Id(c) || char.IsWhiteSpace(c) || c is '.' or ',' or '?' or '[' or ']' or ':' or '@')) return -1;
        }

        return -1;
    }

    private static string Slice(string s, (int Start, int End) r) => s.Substring(r.Start, r.End - r.Start);

    // ---------- structure ----------

    private static readonly HashSet<string> Modifiers = new(StringComparer.OrdinalIgnoreCase)
    {
        "public", "private", "protected", "internal", "global", "static", "readonly", "virtual", "override", "abstract",
        "new", "sealed", "const", "final", "transient", "webservice", "testmethod", "partial", "volatile", "async",
        "with", "without", "inherited", "sharing"
    };

    private sealed class Src
    {
        public string Path, Code, Mask;
        public List<TypeDecl> Types;
        public List<(int, int, string)> Edits = new();
        public Src(string path, string code, bool apex)
        {
            Path = path;
            Set(code, apex);
        }

        public void Set(string code, bool apex = false)
        {
            Code = code;
            Mask = SourceScanner.Mask(code, !apex);
            Types = Scan(this, apex);
            Edits = new();
        }

        public void Flush(bool apex = false)
        {
            if (Edits.Count > 0) Set(Apply(Code, Edits), apex);
        }
    }

    private sealed class TypeDecl
    {
        public Src File;
        public string Kind, Name, Header;
        public int Start, NameAt, Open, Close;
        public TypeDecl Outer;
        public List<Member> Members = new();
        public List<TypeDecl> Nested = new();
        public List<string> Bases = new();
        public List<string> EnumMembers = new();
        public bool Runtime;
        public string Qualified => Outer == null ? Name : Outer.Qualified + "." + Name;
        public TypeDecl Root => Outer == null ? this : Outer.Root;
    }

    private sealed class Member
    {
        public TypeDecl Owner;
        public int Start, End, Body = -1, BodyEnd = -1, Paren = -1, ParenEnd = -1, NameAt = -1, TypeAt = -1, TypeLen;
        public string Header, Name, Type;
        public List<(string Word, int At)> Mods = new();
        public List<(string Type, string Name)> Params = new();
        public bool IsMethod => Paren >= 0;
        public bool IsCtor => IsMethod && string.IsNullOrEmpty(Type);
        public bool IsProperty => !IsMethod && Body >= 0;
        public bool Has(string mod) => Mods.Any(x => x.Word.Equals(mod, StringComparison.OrdinalIgnoreCase));
        public int ModAt(string mod) => Mods.First(x => x.Word.Equals(mod, StringComparison.OrdinalIgnoreCase)).At;
        public string Access => Mods.Select(x => x.Word.ToLowerInvariant()).FirstOrDefault(w => w is "public" or "private" or "protected" or "internal");
        public int Last => Body >= 0 ? BodyEnd : End;
        public string BodyText => Body < 0 ? "" : Owner.File.Mask.Substring(Body, BodyEnd - Body);
    }

    private static readonly Regex TypeRx = new(@"(?<![\w.@])(?<kind>class|interface|enum|struct)\s+(?<name>@?\w+)", I);

    private static List<TypeDecl> Scan(Src f, bool apex)
    {
        var found = new List<TypeDecl>();
        ScanScope(f, 0, f.Mask.Length, null, apex, found);
        return found;
    }

    private static int SkipAttributes(string m, int i, int end, bool apex)
    {
        while (true)
        {
            i = Next(m, i);
            if (i >= end) return i;
            if (!apex && m[i] == '[')
            {
                var c = SourceScanner.FindClose(m, i);
                if (c < 0) return i;
                i = c + 1;
            }
            else if (apex && m[i] == '@')
            {
                i = Next(m, i + 1);
                while (i < end && (Id(m[i]) || m[i] == '.')) i++;
                var n = Next(m, i);
                if (n < end && m[n] == '(')
                {
                    var c = SourceScanner.FindClose(m, n);
                    if (c < 0) return i;
                    i = c + 1;
                }
            }
            else return i;
        }
    }

    private static void ScanScope(Src f, int start, int end, TypeDecl owner, bool apex, List<TypeDecl> found)
    {
        var m = f.Mask;
        var i = start;
        while (i < end)
        {
            var s = SkipAttributes(m, i, end, apex);
            if (s >= end) return;
            var j = s;
            var assigned = false;
            var paren = -1;
            var parenEnd = -1;
            while (j < end)
            {
                var c = m[j];
                if (c is '(' or '[')
                {
                    var close = SourceScanner.FindClose(m, j);
                    if (close < 0) return;
                    if (c == '(' && !assigned && paren < 0) { paren = j; parenEnd = close; }
                    j = close + 1;
                    continue;
                }

                if (c == '=') assigned = true;
                if (c == ';') break;
                if (c == '{')
                {
                    if (!assigned) break;
                    var close = SourceScanner.FindClose(m, j);
                    if (close < 0) return;
                    j = close + 1;
                    continue;
                }

                j++;
            }

            if (j >= end) return;
            var header = m.Substring(s, j - s);
            var bodyEnd = -1;
            if (m[j] == '{')
            {
                bodyEnd = SourceScanner.FindClose(m, j);
                if (bodyEnd < 0) return;
                var t = paren < 0 ? TypeRx.Match(header) : Match.Empty;
                if (t.Success)
                {
                    var decl = new TypeDecl { File = f, Kind = t.Groups["kind"].Value.ToLowerInvariant(), Name = t.Groups["name"].Value, Header = header, Start = s, NameAt = s + t.Groups["name"].Index, Open = j, Close = bodyEnd, Outer = owner };
                    var rest = header.Substring(t.Index + t.Length);
                    var colon = apex ? -1 : rest.IndexOf(':');
                    var list = apex ? Regex.Replace(rest, @"\b(extends|implements)\b", ",", I) : colon >= 0 ? rest.Substring(colon + 1) : "";
                    foreach (var b in Split(list, 0, list.Length, true))
                    {
                        var name = Slice(list, b).Trim();
                        if (name.Length > 0) decl.Bases.Add(name);
                    }

                    found.Add(decl);
                    owner?.Nested.Add(decl);
                    if (decl.Kind != "enum") ScanScope(f, j + 1, bodyEnd, decl, apex, found);
                    else decl.EnumMembers = m.Substring(j + 1, bodyEnd - j - 1).Split(',').Select(x => x.Split('=')[0].Trim()).Where(x => x.Length > 0).ToList();
                    i = bodyEnd + 1;
                    continue;
                }

                if (owner == null)
                {
                    ScanScope(f, j + 1, bodyEnd, null, apex, found);
                    i = bodyEnd + 1;
                    continue;
                }
            }

            if (owner != null && (j > s || bodyEnd >= 0))
            {
                var member = new Member { Owner = owner, Start = s, End = j, Header = header, Body = bodyEnd >= 0 ? j : -1, BodyEnd = bodyEnd, Paren = paren, ParenEnd = parenEnd };
                Parse(member, m);
                owner.Members.Add(member);
            }

            i = (bodyEnd >= 0 ? bodyEnd : j) + 1;
        }
    }

    private static void Parse(Member member, string m)
    {
        var end = member.IsMethod ? member.Paren : member.End;
        if (!member.IsMethod)
        {
            var eq = member.Header.IndexOf('=');
            if (eq >= 0) end = member.Start + eq;
            var comma = -1;
            var parts = Split(m, member.Start, end, true);
            if (parts.Count > 1) comma = parts[0].End;
            if (comma >= 0) end = comma;
        }

        end = Prev(m, end - 1) + 1;
        var s = member.Start;
        while (s < end)
        {
            var w = WordAt(m, s);
            if (w.Length == 0 || !Modifiers.Contains(w) || s + w.Length >= end || !char.IsWhiteSpace(m[s + w.Length])) break;
            member.Mods.Add((w, s));
            s = Next(m, s + w.Length);
        }

        var n = end;
        while (n > s && Id(m[n - 1])) n--;
        if (n > s && m[n - 1] == '@') n--;
        if (n == end) return;
        if (n > s && m[n - 1] == '.') return; // explicit interface implementation
        member.NameAt = n;
        member.Name = m.Substring(n, end - n);
        var te = Prev(m, n - 1) + 1;
        member.TypeAt = s;
        member.TypeLen = Math.Max(0, te - s);
        member.Type = m.Substring(s, member.TypeLen);
        if (!member.IsMethod || string.IsNullOrWhiteSpace(m.Substring(member.Paren + 1, member.ParenEnd - member.Paren - 1))) return;
        foreach (var p in Split(m, member.Paren + 1, member.ParenEnd, true))
        {
            var text = Regex.Replace(Slice(m, p), @"^\s*(\[[^\]]*\]\s*)+", "").Trim();
            text = Regex.Replace(text, @"^final\s+", "", I);
            var pm = Regex.Match(text, @"^(?<t>.+?)(?:\s+|(?<=[>\]]))(?<n>@?\w+)$", RegexOptions.Singleline);
            member.Params.Add(pm.Success ? (pm.Groups["t"].Value.Trim(), pm.Groups["n"].Value) : (text, "_"));
        }
    }

    // ---------- project-wide Apex renames ----------

    private static readonly HashSet<string> CsKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
        "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
        "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while"
    };

    // C# keywords that are legal Apex identifiers. params is a runtime member and stays escaped.
    private static readonly HashSet<string> MemberKeywords = new(StringComparer.Ordinal)
    {
        "fixed", "event", "checked", "unchecked", "out", "base", "internal", "readonly", "sealed", "delegate",
        "as", "is", "in", "using", "namespace", "struct", "typeof", "sizeof", "stackalloc", "unsafe", "extern",
        "explicit", "implicit", "foreach", "uint", "ulong", "ushort", "sbyte", "bool", "default", "const", "goto",
        "case", "operator", "ref", "lock"
    };

    private sealed class Collision
    {
        public string Owner, Name, Field;
        public bool Self;
        public HashSet<string> Family = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> StaticMembers = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class Project
    {
        public HashSet<string> PrivateVirtuals = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> KeywordFields = new(StringComparer.Ordinal);
        public HashSet<string> KeywordMethods = new(StringComparer.Ordinal);
        public List<Collision> Collisions = new();
        public Dictionary<string, string> Bases = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Types = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> SelfMethods = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, HashSet<string>> SelfOwners = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ExternalAssigned = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Regex AssignRx = new(@"(?<![\w])(?<n>[A-Za-z_]\w*)\s*(?:[-+*/|&^]|\?\?)?=(?![=>])|(?<n>[A-Za-z_]\w*)\s*(?:\+\+|--)|(?:\+\+|--)\s*(?:this\.)?(?<n>[A-Za-z_]\w*)");

    public static void Begin(IEnumerable<string> sources, string ns)
    {
        active = Enabled(ns);
        current = active ? Analyze(sources) : null;
    }

    private static readonly Regex PrivateVirtualRx = new(@"\b(?:private\s+(?:virtual|abstract)|(?:virtual|abstract)\s+private)\s+[\w.<>,\s\[\]]+?\s+(\w+)\s*\(", I);

    private static Project Analyze(IEnumerable<string> sources)
    {
        var p = new Project();
        var all = new List<TypeDecl>();
        foreach (var code in sources)
        {
            if (string.IsNullOrEmpty(code)) continue;
            var f = new Src(null, code, true);
            foreach (Match a in AssignRx.Matches(f.Mask))
            {
                var b = At(f.Mask, Prev(f.Mask, a.Index - 1));
                if (b == '.' && !WordBefore(f.Mask, Prev(f.Mask, a.Index - 1)).Equals("this", StringComparison.OrdinalIgnoreCase))
                    p.ExternalAssigned.Add(a.Groups["n"].Value);
            }

            foreach (Match v in PrivateVirtualRx.Matches(f.Mask)) p.PrivateVirtuals.Add(v.Groups[1].Value);
            all.AddRange(f.Types);
        }

        foreach (var t in all.Where(t => t.Kind != "enum"))
        {
            p.Types.Add(t.Name);
            if (t.Bases.Count > 0) p.Bases.TryAdd(t.Name, Simple(t.Bases[0]));
            foreach (var mem in t.Members)
            {
                if (mem.Name == null || mem.IsCtor) continue;
                if (MemberKeywords.Contains(mem.Name) || (mem.IsMethod && mem.Name is "string" or "object" or "int" or "long" or "decimal" or "double" or "char" or "byte" or "float" or "short")) (mem.IsMethod ? p.KeywordMethods : p.KeywordFields).Add(mem.Name);
                if (mem.IsMethod && t.Kind == "class" && mem.Name == t.Name && !mem.Type.Equals(mem.Name, StringComparison.Ordinal))
                {
                    p.SelfMethods.Add(mem.Name);
                    if (!p.SelfOwners.TryGetValue(mem.Name, out var owners)) p.SelfOwners[mem.Name] = owners = new(StringComparer.OrdinalIgnoreCase);
                    owners.Add(t.Name);
                }
                if (mem.IsMethod || t.Kind != "class") continue;
                var nested = t.Nested.FirstOrDefault(n => n.Name.Equals(mem.Name, StringComparison.OrdinalIgnoreCase));
                var self = t.Outer != null && t.Name == mem.Name;
                if (nested == null && !self) continue;
                var c = new Collision { Owner = self ? t.Outer.Name : t.Name, Name = nested?.Name ?? mem.Name, Self = self, Field = mem.Name };
                var target = nested ?? t;
                foreach (var x in target.Members.Where(x => x.Name != null && x.Has("static"))) c.StaticMembers.Add(x.Name);
                if (target.Kind == "enum")
                {
                    c.StaticMembers.UnionWith(target.EnumMembers);
                    c.StaticMembers.Add("values");
                    c.StaticMembers.Add("valueOf");
                }

                c.StaticMembers.Add("class");
                p.Collisions.Add(c);
            }
        }

        foreach (var c in p.Collisions)
        {
            c.Family.Add(c.Owner);
            var grew = true;
            while (grew)
            {
                grew = false;
                foreach (var kv in p.Bases)
                    if (c.Family.Contains(kv.Value) && c.Family.Add(kv.Key)) grew = true;
            }
        }

        return p;
    }

    private static string Simple(string type)
    {
        var g = type.IndexOf('<');
        if (g >= 0) type = type.Substring(0, g);
        type = type.Trim().TrimEnd('?');
        return type.Substring(type.LastIndexOf('.') + 1);
    }

    // ---------- Apex preprocessing ----------

    public static string Preprocess(string apex, string ns)
    {
        if (!Enabled(ns) || string.IsNullOrEmpty(apex)) return apex;
        var p = current ?? Analyze(new[] { apex });
        var f = new Src(null, apex, true);
        StripLocalFinal(f);
        f.Flush(true);
        RenameSelfMethods(f, p);
        f.Flush(true);
        RenameKeywords(f, p);
        f.Flush(true);
        RenameCollisions(f, p);
        f.Flush(true);
        FixBinds(f);
        return Apply(f.Code, f.Edits);
    }

    private static IEnumerable<(TypeDecl Type, Member Member)> Bodies(Src f) =>
        f.Types.SelectMany(t => t.Members.Where(x => x.Body >= 0).Select(x => (t, x)));

    private static readonly Regex LocalFinalRx = new(@"(?<![\w.@])(?:final|transient)\s+(?=[A-Za-z_])", I);

    // `final` on a local only constrains the Apex compiler.
    private static void StripLocalFinal(Src f)
    {
        if (f.Code.IndexOf("final", StringComparison.OrdinalIgnoreCase) < 0 && f.Code.IndexOf("transient", StringComparison.OrdinalIgnoreCase) < 0) return;
        foreach (var (_, mem) in Bodies(f))
        {
            foreach (Match x in LocalFinalRx.Matches(f.Mask.Substring(mem.Body, mem.BodyEnd - mem.Body)))
            {
                var at = mem.Body + x.Index;
                var b = At(f.Mask, Prev(f.Mask, at - 1));
                if (b is '{' or '}' or ';' or '(' or ')') f.Edits.Add((at, x.Length, ""));
            }
        }
    }

    private static List<(int Start, int End)> Queries(string m)
    {
        var list = new List<(int, int)>();
        foreach (Match q in Regex.Matches(m, @"\[\s*(select|find)\b", I))
        {
            var c = SourceScanner.FindClose(m, q.Index);
            if (c > 0) list.Add((q.Index, c));
        }

        return list;
    }

    private static bool InQuery(string m, List<(int Start, int End)> queries, int at)
    {
        foreach (var q in queries)
        {
            if (at <= q.Start || at >= q.End) continue;
            var i = at - 1;
            while (i > q.Start && (Id(m[i]) || m[i] == '.')) i--;
            return At(m, Prev(m, i)) != ':';
        }

        return false;
    }

    private static readonly Regex IdentRx = new(@"(?<![\w@])[A-Za-z_]\w*");

    private static void RenameKeywords(Src f, Project p)
    {
        var m = f.Mask;
        List<(int, int)> queries = null;
        if (p.KeywordFields.Count > 0 || p.KeywordMethods.Count > 0)
        {
            queries = Queries(m);
            var declared = new HashSet<int>(f.Types.SelectMany(t => t.Members).Select(x => x.NameAt));
            var ownFields = new HashSet<string>(f.Types.SelectMany(t => t.Members).Where(x => !x.IsMethod && x.Name != null).Select(x => x.Name));
            var ownMethods = new HashSet<string>(f.Types.SelectMany(t => t.Members).Where(x => x.IsMethod && x.Name != null).Select(x => x.Name));
            var inherited = f.Types.Any(t => t.Bases.Count > 0);
            foreach (Match x in IdentRx.Matches(m))
            {
                var w = x.Value;
                var isField = p.KeywordFields.Contains(w);
                var isMethod = p.KeywordMethods.Contains(w);
                if (!isField && !isMethod) continue;
                var after = At(m, Next(m, x.Index + w.Length));
                var before = At(m, Prev(m, x.Index - 1));
                var call = after == '(';
                var suffix = call && isField && isMethod ? "_m" : KeywordSuffix;
                if (declared.Contains(x.Index)) { f.Edits.Add((x.Index, w.Length, w + suffix)); continue; }
                if (call ? !isMethod : !isField) continue;
                if (InQuery(m, queries, x.Index)) continue;
                if (before == '.')
                {
                    if (w == "new") continue;
                    f.Edits.Add((x.Index, w.Length, w + suffix));
                    continue;
                }

                if (!(call ? ownMethods.Contains(w) : ownFields.Contains(w)) && !inherited) continue;
                // `insert as user` and other keyword uses are followed by another word.
                if (Id(after) && !WordAt(m, Next(m, x.Index + w.Length)).Equals("instanceof", StringComparison.OrdinalIgnoreCase)) continue;
                f.Edits.Add((x.Index, w.Length, w + suffix));
            }
        }

        // Locals named like keywords the earlier pass does not cover.
        foreach (var (_, mem) in Bodies(f))
        {
            var start = mem.IsMethod ? mem.Paren : mem.Body;
            var text = m.Substring(start, mem.BodyEnd - start);
            foreach (Match d in Regex.Matches(text, @"(?<=[\w>\]]\s+)(default|const|goto|case)\s*(?==|;|,|\)|:)"))
            {
                var w = d.Groups[1].Value;
                var at = start + d.Index;
                var type = WordBefore(m, at);
                if (type.Length > 0 && (Modifiers.Contains(type) || Regex.IsMatch(type, "^(return|new|else|throw|when|insert|update|upsert|delete|undelete|merge|instanceof|on)$", I))) continue;
                queries ??= Queries(m);
                if (InQuery(m, queries, at)) continue;
                foreach (Match u in Regex.Matches(m.Substring(at, mem.BodyEnd - at), @"(?<![\w.])" + w + @"\b"))
                {
                    var uat = at + u.Index;
                    if (!InQuery(m, queries, uat)) f.Edits.Add((uat, w.Length, w + KeywordSuffix));
                }
            }
        }
    }

    // C# forbids a method named like its class.
    private static void RenameSelfMethods(Src f, Project p)
    {
        foreach (var name in p.SelfMethods)
        {
            if (f.Code.IndexOf(name, StringComparison.OrdinalIgnoreCase) < 0) continue;
            var owners = new HashSet<string>(p.SelfOwners[name], StringComparer.OrdinalIgnoreCase);
            var grew = true;
            while (grew)
            {
                grew = false;
                foreach (var kv in p.Bases) if (owners.Contains(kv.Value) && owners.Add(kv.Key)) grew = true;
            }

            var m = f.Mask;
            var ctors = f.Types.SelectMany(t => t.Members).Where(x => x.IsCtor).Select(x => x.NameAt).ToHashSet();
            var queries = Queries(m);
            foreach (Match x in Regex.Matches(m, @"(?<![\w@])" + Regex.Escape(name) + @"(?=\s*\()", I))
            {
                if (ctors.Contains(x.Index) || InQuery(m, queries, x.Index)) continue;
                var b = Prev(m, x.Index - 1);
                if (At(m, b) == '.')
                {
                    var recv = WordBefore(m, b);
                    var start = Prev(m, b - 1) - recv.Length + 1;
                    while (start > 0 && (Id(m[start - 1]) || m[start - 1] == '.')) start--;
                    if (WordBefore(m, start).Equals("new", StringComparison.OrdinalIgnoreCase)) continue;
                    // Static calls on runtime types such as Messaging.sendEmail keep their name.
                    if (!owners.Contains(recv) && recv is not ("this" or "super") && IsRuntimeMethod(name)) continue;
                    var path = m.Substring(Math.Max(0, start), b - Math.Max(0, start));
                    if (path.Contains('.') && Runtime.Value.Types.Keys.Any(k => k.Equals(path, StringComparison.OrdinalIgnoreCase))) continue;
                    if (recv.Length > 0 && !owners.Contains(recv) && !p.Types.Contains(recv) && Runtime.Value.Types.Keys.Any(k => k.Equals(recv, StringComparison.OrdinalIgnoreCase)) && char.IsUpper(recv[0])) continue;
                }
                else
                {
                    if (WordBefore(m, x.Index).Equals("new", StringComparison.OrdinalIgnoreCase)) continue;
                    var visible = false;
                    for (var t = Innermost(f, x.Index); t != null && !visible; t = t.Outer) visible = owners.Contains(t.Name);
                    if (!visible) continue;
                }

                f.Edits.Add((x.Index + x.Length, 0, "_m"));
            }
        }
    }

    private static readonly HashSet<string> RuntimeMethods = new(StringComparer.Ordinal)
    {
        "iterator", "hasNext", "next", "newInstance", "size", "isEmpty", "clone", "add", "addAll", "remove", "clear", "contains",
        "containsKey", "keySet", "values", "put", "putAll", "sort", "indexOf", "equals", "hashCode", "toString", "valueOf",
        "debug", "replaceAll", "replaceFirst", "capitalize", "uncapitalize", "startsWith", "endsWith", "lastIndexOf", "toUpperCase", "toLowerCase", "toLower", "toUpper", "charAt", "repeat", "reverse", "left", "right", "mid", "countMatches", "deleteWhitespace", "normalizeSpace", "escapeHtml4", "unescapeHtml4", "difference", "getName", "getLabel", "getDescribe", "getType", "getValue", "getMessage", "format", "split", "trim", "substring",
        "length", "replace", "execute", "start", "finish", "call", "compareTo", "getSObjectType", "getSObject", "putSObject"
    };

    // Methods that share a name with runtime methods keep it, so calls on runtime receivers still bind.
    public static bool IsRuntimeMethod(string name) => RuntimeMethods.Contains(name);

    public static bool IsRuntimePath(string path) => Runtime.Value.Types.ContainsKey(path);

    private static bool IsTypeUse(string m, int at, int len, TypeDecl scope)
    {
        var bi = Prev(m, at - 1);
        var ai = Next(m, at + len);
        char b = At(m, bi), a = At(m, ai);
        var prev = WordBefore(m, at).ToLowerInvariant();
        if (prev is "new" or "extends" or "implements" or "instanceof" or "class" or "interface" or "enum") return true;
        if (Id(a))
        {
            var next = WordAt(m, ai).ToLowerInvariant();
            return next is not ("instanceof" or "in");
        }

        if (b is '<' or ',' && a is '>' or ',')
        {
            var o = b == '<' ? bi : GenericOpenBefore(m, bi);
            if (o > 0 && Id(m[o - 1]) && GenericClose(m, o) > 0) return true;
        }

        if (b == '(' && a == ')')
        {
            var n = At(m, Next(m, ai + 1));
            var before = At(m, Prev(m, bi - 1));
            var pw = WordBefore(m, bi).ToLowerInvariant();
            if ((Id(n) || n is '(' or '\u0001' or '[') && (!Id(before) || pw == "return") && before is not (')' or ']')) return true;
        }

        if (a == '[' && At(m, Next(m, ai + 1)) == ']') return true;
        if (b == ',' && a is '{' or ',' && scope != null && at < scope.Open) return true;
        return false;
    }

    private static int GenericOpenBefore(string m, int i)
    {
        var depth = 0;
        for (; i >= 0; i--)
        {
            var c = m[i];
            if (c == '>') depth++;
            else if (c == '<') { if (depth-- == 0) return i; }
            else if (!(Id(c) || char.IsWhiteSpace(c) || c is '.' or ',')) return -1;
        }

        return -1;
    }

    private static TypeDecl Innermost(Src f, int at)
    {
        TypeDecl best = null;
        foreach (var t in f.Types)
            if (t.Start <= at && at <= t.Close) best = t;
        return best;
    }

    // A field or property named like a nested type: the type gets a distinct name.
    private static void RenameCollisions(Src f, Project p)
    {
        if (p.Collisions.Count == 0) return;
        var m = f.Mask;
        foreach (var c in p.Collisions)
        {
            if (!f.Code.Contains(c.Name, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (Match x in Regex.Matches(m, @"(?<![\w@])" + Regex.Escape(c.Name) + @"\b", I))
            {
                var at = x.Index;
                var bi = Prev(m, at - 1);
                var ai = Next(m, at + x.Length);
                var scope = Innermost(f, at);
                var chainStart = at;
                if (At(m, bi) == '.')
                {
                    var recv = WordBefore(m, bi);
                    if (!c.Family.Contains(recv)) continue;
                    chainStart = Prev(m, bi - 1) - recv.Length + 1;
                }
                else
                {
                    var visible = false;
                    for (var t = scope; t != null && !visible; t = t.Outer) visible = c.Family.Contains(t.Name);
                    if (!visible) continue;
                }

                var type = IsTypeUse(m, chainStart, at + x.Length - chainStart, scope);
                if (!type && At(m, ai) == '.')
                {
                    var member = WordAt(m, Next(m, ai + 1));
                    type = c.StaticMembers.Contains(member);
                }

                if (!type && At(m, ai) == '(' && scope != null && scope.Name == c.Name && scope.Members.Any(k => k.IsCtor && k.NameAt == at)) type = true;
                if (type) f.Edits.Add(x.Value == c.Name ? (at + x.Length, 0, TypeSuffix) : (at, x.Length, c.Name + TypeSuffix));
                else if (x.Value != c.Field && At(m, ai) == '?' && At(m, ai + 1) == '.') f.Edits.Add((at, x.Length, c.Field));
            }
        }
    }

    // `:new Map<Id, SObject>(rows).keySet()` needs parentheses so the bind is carried whole.
    private static void FixBinds(Src f)
    {
        var m = f.Mask;
        foreach (var q in Queries(m))
        {
            for (var i = m.IndexOf(':', q.Start); i >= 0 && i < q.End; i = m.IndexOf(':', i + 1))
            {
                var s = Next(m, i + 1);
                if (!WordAt(m, s).Equals("new", StringComparison.OrdinalIgnoreCase)) continue;
                var j = Next(m, s + 3);
                while (j < q.End && (Id(m[j]) || m[j] == '.')) j++;
                if (At(m, j) == '<') { j = GenericClose(m, j); if (j < 0) continue; j++; }
                j = Next(m, j);
                if (At(m, j) is not ('(' or '{' or '[')) continue;
                var end = ChainEnd(m, j);
                if (end < 0 || end > q.End) continue;
                f.Edits.Add((s, 0, "("));
                f.Edits.Add((end, 0, ")"));
                i = end;
            }
        }
    }

    private static int ChainEnd(string m, int i)
    {
        while (i < m.Length)
        {
            var c = m[i];
            if (c is '(' or '[' or '{')
            {
                var close = SourceScanner.FindClose(m, i);
                if (close < 0) return -1;
                i = close + 1;
            }
            else if (c == '.' || (c == '?' && At(m, i + 1) == '.'))
            {
                i += c == '.' ? 1 : 2;
                while (i < m.Length && Id(m[i])) i++;
            }
            else break;
        }

        return i;
    }

    // ---------- generation ----------

    private static readonly Regex EnumRx = new(@"(?<![\w.])enum\s+\w+\s*\{", I);
    private static readonly Regex RiskyEnumRx = new(@"^(with|public|private|protected|static|abstract|final|global|webservice|override|virtual|testmethod|inherited|transient)", I);

    public static string Generate(string apex, string ns)
    {
        if (!Enabled(ns)) return ApexToCSharpHelpers.ConvertToCSharp(apex, ns);
        var ast = ParseAst(apex);
        var gen = new Generator { Project = current ?? Analyze(new[] { apex }) };
        if (!string.IsNullOrWhiteSpace(ns)) gen.Namespace = ns;
        ast.Accept(gen);
        return gen.Output;
    }

    private static MemberDeclarationSyntax ParseAst(string apex)
    {
        if (apex.IndexOf("enum", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            var m = SourceScanner.Mask(apex, false);
            var edits = new List<(int, int, string)>();
            foreach (Match e in EnumRx.Matches(m))
            {
                var open = e.Index + e.Length - 1;
                var close = SourceScanner.FindClose(m, open);
                if (close < 0) continue;
                foreach (var part in Split(m, open + 1, close))
                {
                    var s = Next(m, part.Start);
                    if (s >= part.End) continue;
                    var w = WordAt(m, s);
                    if (w.Length > 0 && (ApexKeywords.ReservedWords.Contains(w) || RiskyEnumRx.IsMatch(w))) edits.Add((s, 0, EnumPrefix));
                }
            }

            apex = Apply(apex, edits);
        }

        return ApexSharpParser.GetApexAst(apex);
    }

    private sealed class Generator : CSharpCodeGenerator
    {
        public Project Project;
        private readonly Stack<ClassDeclarationSyntax> classes = new();
        public string Output => Code.ToString();

        protected override IAnnotatedSyntax ConvertModifiersAndAnnotations(IAnnotatedSyntax ownerNode)
        {
            var result = base.ConvertModifiersAndAnnotations(ownerNode);
            // An override stays overridable in C# unless sealed.
            if (result.Modifiers.Contains("override")) result.Modifiers.RemoveAll(x => x == "virtual");
            return result;
        }

        public override void VisitEnumMember(EnumMemberDeclarationSyntax node)
        {
            if (node.Identifier.StartsWith(EnumPrefix, StringComparison.Ordinal)) node.Identifier = node.Identifier.Substring(EnumPrefix.Length);
            if (CsKeywords.Contains(node.Identifier)) node.Identifier = "@" + node.Identifier;
            base.VisitEnumMember(node);
        }

        protected override void AppendClassMembers(ClassDeclarationSyntax node, IEnumerable<MemberDeclarationSyntax> classMembers = null)
        {
            if (node.Members != null && !node.IsInterface)
            {
                for (var i = 0; i < node.Members.Count; i++)
                {
                    if (node.Members[i] is MethodDeclarationSyntax md && md is not ConstructorDeclarationSyntax &&
                        string.Equals(md.Identifier, node.Identifier, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(md.ReturnType?.Identifier, md.Identifier, StringComparison.Ordinal))
                    {
                        md.Identifier = node.Identifier;
                        md.ReturnType.Identifier = node.Identifier;
                        node.Members[i] = new ConstructorDeclarationSyntax(md);
                    }
                }
            }

            classes.Push(node);
            base.AppendClassMembers(node, classMembers);
            classes.Pop();
        }

        public override void VisitPropertyDeclaration(PropertyDeclarationSyntax node)
        {
            foreach (var a in node.Accessors)
            {
                a.Modifiers?.RemoveAll(x => x is "global" or "public");
            }

            var getter = node.Getter;
            if (getter != null && !getter.IsEmpty && node.Setter == null && classes.Count > 0 && !node.Modifiers.Contains("abstract") &&
                !node.Modifiers.Contains("override") && !classes.Peek().IsInterface)
            {
                var name = Regex.Escape(node.Identifier);
                var owner = classes.Peek();
                var self = @"(?:(?<![\w.])(?:this|" + Regex.Escape(owner.Identifier) + @")\s*\.\s*|(?<![\w.]))" + name + @"\s*(?:[-+*/|&^]|\?\?)?=(?![=>])";
                var rx = new Regex(self, I);
                var assigned = owner.Members.Where(x => x != node && x is not ClassDeclarationSyntax && x is not EnumDeclarationSyntax)
                    .Any(x => Texts(x).Any(t => rx.IsMatch(t)));
                // Only a getter that reads its own backing value can have an implicit setter.
                if (!assigned && Project.ExternalAssigned.Contains(node.Identifier))
                {
                    var read = new Regex(@"(?:(?<![\w.])(?:this|" + Regex.Escape(owner.Identifier) + @")\s*\.\s*|(?<![\w.]))" + name + @"(?![\w])(?!\s*\()", I);
                    assigned = Texts(getter).Any(t => read.IsMatch(t));
                }

                if (assigned) node.Accessors.Add(new AccessorDeclarationSyntax { IsGetter = false });
            }

            base.VisitPropertyDeclaration(node);
        }

        private static IEnumerable<string> Texts(BaseSyntax node)
        {
            foreach (var n in node.DescendantNodesAndSelf())
            {
                var t = n is ExpressionSyntax e ? e.ExpressionString : n is StatementSyntax s ? s.Body : null;
                if (!string.IsNullOrEmpty(t)) yield return SourceScanner.Mask(t, false);
            }
        }

        private bool dmlStatement;

        public override void VisitVariableDeclaration(VariableDeclarationSyntax node)
        {
            // The parser reads some DML statements, such as `undelete x;`, as declarations.
            dmlStatement = node.Type?.Identifier?.ToLowerInvariant() is "insert" or "update" or "upsert" or "delete" or "undelete" or "merge" or "return" or "throw" or "var";
            base.VisitVariableDeclaration(node);
            dmlStatement = false;
        }

        public override void VisitVariableDeclarator(VariableDeclaratorSyntax node)
        {
            base.VisitVariableDeclarator(node);
            // Apex locals default to null.
            if (node.Expression == null && !dmlStatement) Append(" = default");
        }

        public override void VisitStatement(StatementSyntax node)
        {
            if (!string.IsNullOrWhiteSpace(node.Body)) node.Body = RewriteExpression(node.Body);
            base.VisitStatement(node);
        }

        public override void VisitExpression(ExpressionSyntax node)
        {
            var expr = RewriteExpression(node.ExpressionString);
            foreach (var part in GenericExpressionHelper.Split(expr))
            {
                if (part.StartsWith("'")) AppendStringLiteral(part);
                else if (part.StartsWith("[")) AppendSoqlQuery(part);
                else AppendExpressionPart(part);
            }
        }
    }

    private static readonly Regex NewRx = new(@"(?<![\w.])new\s+(?<type>[A-Za-z_][\w.]*)\s*(?<open>[(<])", I);
    private static readonly Regex NamedRx = new(@"^\s*@?[A-Za-z_]\w*\s*=(?![=>])");

    // Converts `new T(F = v)` and `new Map<K, V>{k => v}` with balanced delimiters at any depth.
    private static string RewriteExpression(string expr)
    {
        if (string.IsNullOrEmpty(expr) || expr.IndexOf("new", StringComparison.OrdinalIgnoreCase) < 0) return expr;
        var m = SourceScanner.Mask(expr, false);
        return RewriteRange(expr, m, 0, expr.Length);
    }

    private static string RewriteRange(string s, string m, int start, int end)
    {
        var sb = new StringBuilder();
        var at = start;
        var x = NewRx.Match(m, start, end - start);
        while (x.Success)
        {
            var type = x.Groups["type"].Value;
            var open = x.Groups["open"].Index;
            var resume = x.Index + x.Length;
            if (m[open] == '(')
            {
                var close = SourceScanner.FindClose(m, open);
                if (close > open && close < end && NamedRx.IsMatch(m.Substring(open + 1, close - open - 1)))
                {
                    sb.Append(s, at, x.Index - at).Append("new ").Append(type).Append(" { ").Append(RewriteRange(s, m, open + 1, close)).Append(" }");
                    at = resume = close + 1;
                }
            }
            else if (type.Equals("Map", StringComparison.OrdinalIgnoreCase) || type.Equals("System.Map", StringComparison.OrdinalIgnoreCase))
            {
                var g = GenericClose(m, open);
                var brace = g < 0 ? -1 : Next(m, g + 1);
                if (brace >= 0 && brace < end && m[brace] == '{')
                {
                    var close = SourceScanner.FindClose(m, brace);
                    if (close > brace && close < end)
                    {
                        var pairs = new List<string>();
                        var ok = true;
                        foreach (var part in Split(m, brace + 1, close))
                        {
                            if (string.IsNullOrWhiteSpace(Slice(m, part))) continue;
                            var arrow = FindArrow(m, part.Start, part.End);
                            if (arrow < 0) { ok = false; break; }
                            pairs.Add("{" + RewriteRange(s, m, part.Start, arrow).Trim() + ", " + RewriteRange(s, m, arrow + 2, part.End).Trim() + "}");
                        }

                        if (ok && pairs.Count > 0)
                        {
                            sb.Append(s, at, brace - at).Append('{').Append(string.Join(", ", pairs)).Append('}');
                            at = resume = close + 1;
                        }
                    }
                }
            }

            if (resume >= end) break;
            x = NewRx.Match(m, resume, end - resume);
        }

        return sb.Append(s, at, end - at).ToString();
    }

    private static int FindArrow(string m, int start, int end)
    {
        for (var i = start; i < end - 1; i++)
        {
            if (m[i] is '(' or '[' or '{')
            {
                var c = SourceScanner.FindClose(m, i);
                if (c < 0) return -1;
                i = c;
            }
            else if (m[i] == '=' && m[i + 1] == '>') return i;
        }

        return -1;
    }

    // ---------- equality ----------

    private static readonly Regex EqRx = new(@"(?<![=!<>])(==|!=)(?!=)");

    public static string RewriteEquality(string code)
    {
        var m = SourceScanner.Mask(code, true);
        if (!EqRx.IsMatch(m)) return code;
        var edits = new List<(int, int, string)>();
        var done = new List<(int Start, int End)>();
        foreach (Match op in EqRx.Matches(m))
        {
            var left = LeftOperand(m, op.Index);
            var right = RightOperand(m, op.Index + 2);
            if (left >= op.Index || right <= op.Index + 2) continue;
            // Chained comparisons take the previous result as their left operand.
            var chained = done.Where(d => d.End <= op.Index && d.End > left).OrderBy(d => d.Start).FirstOrDefault();
            if (chained.End > 0 && chained.Start < left) left = chained.Start;
            if (code.Substring(left, op.Index - left).Contains("ApexEquals.")) continue;
            var fn = op.Value == "==" ? "ApexEquals.Eq(" : "ApexEquals.Neq(";
            // Outer (later, chained) openings go before inner ones at the same index.
            edits.Insert(0, (left, 0, fn));
            edits.Add((op.Index, 2, ","));
            edits.Add((right, 0, ")"));
            done.Add((left, right));
        }

        return Apply(code, edits);
    }

    private static bool IsStop(string m, int i)
    {
        var c = m[i];
        var prev = At(m, i - 1);
        var next = At(m, i + 1);
        switch (c)
        {
            case ';' or ',': return true;
            case '?': return next != '.' && next != '[';
            case ':': return prev != ':' && next != ':';
            // Apex binds &, | and ^ more loosely than equality.
            case '&' or '|' or '^': return true;
            case '=':
                if (next == '=' || prev is '=' or '!') return false;
                return true;
        }

        return false;
    }

    private static bool IsInitializer(string m, int open)
    {
        var from = Math.Max(0, open - 300);
        var head = m.Substring(from, open - from);
        if (Regex.IsMatch(head, @"\bnew\s+[\w.<>,\s\[\]?:]+(?:\([^()]*\))?\s*$")) return true;
        // A pair inside a map initializer.
        var b = At(head, Prev(head, head.Length - 1));
        if (b is '{' or ',')
        {
            var depth = 0;
            for (var i = open - 1; i >= 0; i--)
            {
                if (m[i] == '}') depth++;
                else if (m[i] == '{' && depth-- == 0) return IsInitializer(m, i);
            }
        }

        return false;
    }

    private static int LeftOperand(string m, int op)
    {
        var i = op - 1;
        while (i >= 0)
        {
            var c = m[i];
            if (c is ')' or ']')
            {
                var o = FindOpen(m, i);
                if (o < 0) break;
                i = o - 1;
                continue;
            }

            if (c == '}')
            {
                var o = FindOpen(m, i);
                if (o < 0 || !IsInitializer(m, o)) break;
                i = o - 1;
                continue;
            }

            if (c is '(' or '[' or '{') break;
            if (c == '>')
            {
                var g = GenericSpan.Start(m, i);
                if (g < 0 && At(m, i + 1) == ')') g = GenericOpen(m, i);
                if (g >= 0) { i = g - 1; continue; }
            }

            if (IsStop(m, i)) break;
            i--;
        }

        var start = Next(m, i + 1);
        if (start < op) start = Next(m, start + Wide4ACompat.OperandPrefix(m, start, op));
        while (start < op)
        {
            var w = WordAt(m, start);
            if (w is "return" or "else" or "do" or "case" or "throw" or "when" or "in" or "yield") { start = Next(m, start + w.Length); continue; }
            // A braceless body follows the header of its statement.
            if (w is "if" or "while" or "for" or "foreach" && At(m, Next(m, start + w.Length)) == '(')
            {
                var close = SourceScanner.FindClose(m, Next(m, start + w.Length));
                if (close > 0 && close < op) { start = Next(m, close + 1); continue; }
            }
            break;
        }

        return start;
    }

    private static int RightOperand(string m, int from)
    {
        var i = from;
        while (i < m.Length)
        {
            var c = m[i];
            if (c is '(' or '[' or '{')
            {
                var close = SourceScanner.FindClose(m, i);
                if (close < 0) break;
                i = close + 1;
                continue;
            }

            if (c is ')' or ']' or '}') break;
            if (c == '<')
            {
                var g = GenericSpan.End(m, i);
                if (g < 0 && i > 0 && Id(m[i - 1]))
                {
                    var gc = GenericClose(m, i);
                    if (gc > 0 && At(m, gc + 1) == ')') g = gc;
                }

                if (g >= 0) { i = g + 1; continue; }
            }

            if (c is '=' or '!' && At(m, i + 1) == '=') break;
            if (IsStop(m, i)) break;
            i++;
        }

        return Prev(m, i - 1) + 1;
    }

    // ---------- runtime model ----------

    private sealed class RuntimeModel
    {
        public Dictionary<string, TypeDecl> Types = new(StringComparer.Ordinal);
        public HashSet<string> SObjects = new(StringComparer.Ordinal);
    }

    private static readonly Lazy<RuntimeModel> Runtime = new(LoadRuntime);

    // Read from embedded runtime sources so the result does not depend on build order.
    private static RuntimeModel LoadRuntime()
    {
        var model = new RuntimeModel();
        var asm = typeof(ClassStructureSupport).Assembly;
        foreach (var res in asm.GetManifestResourceNames().Select(n => n.Replace('\\', '/')).Where(n => n.StartsWith("RtSrc.SObjects/", StringComparison.Ordinal) || n.StartsWith("RtSrc.System/", StringComparison.Ordinal)).OrderBy(n => n.Substring(n.IndexOf('/') + 1) + ".cs", StringComparer.Ordinal))
        {
            using var reader = new StreamReader(asm.GetManifestResourceStream(res) ?? asm.GetManifestResourceStream(res.Replace('/', '\\')));
            var text = reader.ReadToEnd();
            foreach (Match c in Regex.Matches(text, @"\bclass (\w+) : SObject\b")) model.SObjects.Add(c.Groups[1].Value);
            foreach (Match c in Regex.Matches(text, @"^public (?:(?:static|sealed|abstract|partial) )*(class|enum|struct) (\w+)", RegexOptions.Multiline))
                model.Types.TryAdd(c.Groups[2].Value, new TypeDecl { Name = c.Groups[2].Value, Kind = c.Groups[1].Value, Runtime = true, Header = "" });
            string top = null;
            foreach (Match c in Regex.Matches(text, @"^(?<ind>[ \t]*)public (?:(?:static|sealed|abstract|partial|readonly) )*(?<k>class|enum|struct|interface) (?<n>\w+)", RegexOptions.Multiline))
            {
                if (c.Groups["ind"].Length == 0) top = c.Groups["n"].Value;
                else if (top != null && c.Groups["k"].Value != "interface")
                {
                    var nested = top + "." + c.Groups["n"].Value;
                    model.Types.TryAdd(nested, new TypeDecl { Name = nested, Kind = c.Groups["k"].Value, Runtime = true, Header = "" });
                }
            }

            foreach (Match c in Regex.Matches(text, @"^(?<ind>[ \t]*)public interface (?<n>\w+)\s*\{(?<b>[^{}]*)\}", RegexOptions.Multiline))
            {
                var name = c.Groups["n"].Value;
                if (c.Groups["ind"].Length > 0)
                {
                    var outer = Regex.Matches(text.Substring(0, c.Index), @"^public (?:(?:static|sealed|abstract|partial) )*class (\w+)", RegexOptions.Multiline).LastOrDefault();
                    if (outer == null) continue;
                    name = outer.Groups[1].Value + "." + name;
                }

                var src = new Src(null, "interface I {" + c.Groups["b"].Value + "}", false);
                var d = src.Types[0];
                d.Name = name;
                d.Runtime = true;
                d.Members.RemoveAll(x => x.Name == null || !x.IsMethod || x.Body >= 0 || x.Has("static") || x.Type.Contains('[') || x.Params.Any(q => q.Type.Contains('[') || q.Type.StartsWith("params")));
                model.Types[name] = d;
            }
        }

        return model;
    }

    private sealed class World
    {
        public Dictionary<string, TypeDecl> Types = new(StringComparer.Ordinal);
        public HashSet<string> SObjects = new(Runtime.Value.SObjects, StringComparer.Ordinal);
        public List<TypeDecl> All = new();

        public World(IEnumerable<Src> files)
        {
            foreach (var f in files)
                foreach (var t in f.Types)
                {
                    All.Add(t);
                    Types[t.Qualified] = t;
                }

            foreach (var t in All) Types.TryAdd(t.Name, t);
        }

        public static string Strip(string type)
        {
            type = type.Trim();
            foreach (var pre in new[] { "global::Apex.System.", "Apex.System.", "System.", "Schema." })
                if (type.StartsWith(pre, StringComparison.Ordinal)) return type.Substring(pre.Length);
            return type;
        }

        public TypeDecl Find(string type, TypeDecl scope)
        {
            if (string.IsNullOrEmpty(type)) return null;
            var g = type.IndexOf('<');
            var name = (g >= 0 ? type.Substring(0, g) : type).Trim();
            for (var s = scope; s != null; s = s.Outer)
            {
                if (Types.TryGetValue(s.Qualified + "." + name, out var n)) return n;
                if (s.Name == name && s.Outer != null) return s;
            }

            for (var s = scope; s != null; s = s.Outer)
            {
                var b = BaseClass(s, 0);
                for (var k = 0; b != null && k < 10; k++, b = BaseClass(b, 0))
                    if (Types.TryGetValue(b.Qualified + "." + name, out var n)) return n;
            }

            if (Types.TryGetValue(name, out var t) && (t.Outer == null || scope == null || t.Root == scope.Root)) return t;
            if (name.Contains('.') && Types.TryGetValue(name, out t)) return t;
            if (Runtime.Value.Types.TryGetValue(Strip(name), out var r)) return r;
            return null;
        }

        private TypeDecl BaseClass(TypeDecl t, int depth)
        {
            if (t.Kind != "class" || t.Bases.Count == 0 || depth > 10) return null;
            var name = t.Bases[0];
            if (name.Contains('<')) return null;
            TypeDecl b = null;
            for (var s = t.Outer; s != null && b == null; s = s.Outer)
            {
                Types.TryGetValue(s.Qualified + "." + name, out b);
                if (b == null && s.Name == name) b = s;
            }

            if (b == null) Types.TryGetValue(name, out b);
            return b != null && b.Kind == "class" && b != t ? b : null;
        }

        public TypeDecl Base(TypeDecl t) => BaseClass(t, 0);

        public List<TypeDecl> Chain(TypeDecl t)
        {
            var list = new List<TypeDecl>();
            for (var c = t; c != null && !list.Contains(c); c = Base(c)) list.Add(c);
            return list;
        }

        public List<TypeDecl> Interfaces(TypeDecl t, bool direct)
        {
            var list = new List<TypeDecl>();
            void Add(TypeDecl owner)
            {
                foreach (var b in owner.Bases)
                {
                    var i = Find(b, owner.Kind == "interface" ? owner : owner.Outer ?? owner);
                    if (i == null || i.Kind != "interface" || list.Contains(i)) continue;
                    list.Add(i);
                    Add(i);
                }
            }

            if (direct) Add(t); else foreach (var c in Chain(t)) Add(c);
            return list;
        }

        // Canonical spelling of a type as seen from `scope`.
        public string Canon(string type, TypeDecl scope)
        {
            type = Regex.Replace(type, @"\s+", "");
            if (type.EndsWith("?")) return Canon(type.Substring(0, type.Length - 1), scope) + "?";
            var g = type.IndexOf('<');
            if (g >= 0 && type.EndsWith(">"))
            {
                var inner = type.Substring(g + 1, type.Length - g - 2);
                return Canon(type.Substring(0, g), scope) + "<" + string.Join(",", Split(inner, 0, inner.Length, true).Select(p => Canon(Slice(inner, p), scope))) + ">";
            }

            var d = Find(type, scope);
            if (d != null) return d.Qualified;
            return Strip(type);
        }

        public string Qualify(string type, TypeDecl scope) =>
            Regex.Replace(type, @"(?<![\w.:])[A-Za-z_]\w*(?:\.\w+)*", x =>
            {
                var d = Find(x.Value, scope);
                if (d == null) return x.Value;
                if (d.Runtime && Runtime.Value.SObjects.Contains(d.Name)) return "global::Apex.SObjects." + d.Name;
                return d.Runtime ? Rt + d.Name : d.Qualified;
            });
    }

    private static string Sig(World w, Member m) => m.Name + "(" + string.Join(",", m.Params.Select(p => w.Canon(p.Type, m.Owner))) + ")";

    private static IEnumerable<Member> Methods(TypeDecl t) => t.Members.Where(x => x.IsMethod && !x.IsCtor && x.Name != null);

    // ---------- postprocessing ----------

    public static void Postprocess(IEnumerable<TranspileResult> results, string dir, string ns)
    {
        privateVirtuals = current?.PrivateVirtuals;
        current = null;
        active = false;
        if (!Enabled(ns)) return;
        var files = results.Where(r => r.Success).Select(r => r.OutputPath).Distinct().Select(f => new Src(f, File.ReadAllText(f), false)).ToList();
        var original = files.ToDictionary(f => f.Path, f => f.Code);

        foreach (var f in files)
        {
            FixDeclarations(f);
            f.Flush();
        }

        var w = new World(files);
        var custom = Path.Combine(dir, "MoxygenCustomObjects.cs");
        if (File.Exists(custom))
            foreach (Match c in Regex.Matches(File.ReadAllText(custom), @"class (\w+) : SObject")) w.SObjects.Add(c.Groups[1].Value);

        foreach (var generated in CatalogSchemaSupport.GeneratedNames) w.SObjects.Add(generated);

        QualifyBases(w);
        QualifyInheritedNested(w);
        UnshadowRuntimeTypes(w);
        FixExceptions(w);
        InheritObjectMethods(w);
        DeclareMissingAbstracts(w);
        foreach (var f in files) f.Flush();
        w = Rebuild(w, files);
        FixOverrides(w);
        foreach (var f in files) f.Flush();
        w = Rebuild(w, files);
        BridgeInterfaces(w);
        foreach (var f in files) f.Flush();
        w = Rebuild(w, files);

        foreach (var f in files)
        {
            FixSObjectType(f, w);
            f.Flush();
        }

        foreach (var f in files)
            if (f.Code != original[f.Path]) File.WriteAllText(f.Path, f.Code);
    }

    private static World Rebuild(World old, List<Src> files)
    {
        var w = new World(files);
        w.SObjects = old.SObjects;
        return w;
    }

    private static void FixDeclarations(Src f)
    {
        var m = f.Mask;
        foreach (Match x in Regex.Matches(m, @"(?<=\.)(?<w>[a-z]+)\b"))
        {
            if (CsKeywords.Contains(x.Value) && x.Value != "this") f.Edits.Add((x.Index, 0, "@"));
        }

        foreach (var t in f.Types.Where(t => t.Kind == "class"))
        {
            foreach (var mem in t.Members)
            {
                if (mem.Name == null) continue;
                // Canonicalization can respell a constructor after a same-named method.
                if (mem.IsCtor && mem.Name != t.Name && mem.Name.Equals(t.Name, StringComparison.OrdinalIgnoreCase))
                    f.Edits.Add((mem.NameAt, mem.Name.Length, t.Name));
                if (mem.Has("override") && mem.Has("virtual")) f.Edits.Add((mem.ModAt("virtual"), 7, ""));
            }
        }
    }

    // C# resolves a base list outside the class body, where the class's own nested types are hidden.
    private static void QualifyBases(World w)
    {
        foreach (var t in w.All.Where(t => t.Nested.Count > 0 && t.Bases.Count > 0))
        {
            var from = t.NameAt + t.Name.Length;
            foreach (Match x in Regex.Matches(t.Header.Substring(from - t.Start), @"(?<![\w.:])[A-Za-z_]\w*"))
                if (t.Nested.Any(n => n.Name == x.Value)) t.File.Edits.Add((from + x.Index, 0, t.Qualified + "."));
        }
    }

    // A subclass sees the nested types declared beside its base class.
    private static void QualifyInheritedNested(World w)
    {
        foreach (var t in w.All.Where(t => t.Kind == "class" && t.Bases.Count > 0))
        {
            var inherited = new Dictionary<string, TypeDecl>();
            foreach (var b in w.Chain(t).Skip(1))
                for (var o = b.Outer; o != null; o = o.Outer)
                    if (o.Root != t.Root)
                        foreach (var n in o.Nested)
                            if (w.Find(n.Name, t) is var hit && (hit == null || hit.Runtime) && !t.Members.Any(x => x.Name == n.Name)) inherited.TryAdd(n.Name, n);
            if (inherited.Count == 0) continue;
            var m = t.File.Mask;
            foreach (Match x in Regex.Matches(m.Substring(t.Open, t.Close - t.Open), @"(?<![\w.@:])[A-Za-z_]\w*"))
            {
                if (!inherited.TryGetValue(x.Value, out var n)) continue;
                var at = t.Open + x.Index;
                if (At(m, Prev(m, at - 1)) == '.') continue;
                var next = Next(m, at + x.Length);
                var a = At(m, next);
                // `Database.SaveResult` in a subclass of an inner `Database` still means the runtime type.
                if (a == '.' && Runtime.Value.Types.ContainsKey(n.Name))
                {
                    var inner = WordAt(m, Next(m, next + 1));
                    if (!n.Nested.Any(k => k.Name == inner) && !n.Members.Any(k => k.Name == inner)) continue;
                }

                if (a == '.' || IsTypeUse(m, at, x.Length, t)) t.File.Edits.Add((at, 0, n.Outer.Qualified + "."));
            }
        }
    }

    // `Database.SaveResult` inside a class with its own inner `Database` still means the runtime type.
    private static void UnshadowRuntimeTypes(World w)
    {
        foreach (var root in w.All.Where(t => t.Outer == null))
        {
            var shadows = root.Nested.Where(n => Runtime.Value.Types.ContainsKey(n.Name)).ToDictionary(n => n.Name);
            if (shadows.Count == 0) continue;
            var m = root.File.Mask;
            foreach (Match x in Regex.Matches(m.Substring(root.Open, root.Close - root.Open), @"(?<![\w.:])(?<o>\w+)\.(?<i>\w+)"))
            {
                if (!shadows.TryGetValue(x.Groups["o"].Value, out var n)) continue;
                var inner = x.Groups["i"].Value;
                if (n.Nested.Any(k => k.Name == inner) || n.Members.Any(k => k.Name == inner)) continue;
                if (Runtime.Value.Types.ContainsKey(x.Value)) root.File.Edits.Add((root.Open + x.Index, 0, Rt));
            }
        }
    }

    // Apex gives every exception subclass the standard constructors, including indirect ones.
    private static void FixExceptions(World w)
    {
        // Apex accepts override on equals and hashCode even when no Apex base class declares them.
        foreach (var t in w.All.Where(t => t.Kind == "class"))
        {
            var chain = w.Chain(t);
            var top = chain[^1];
            if (top.Bases.Count > 0 && w.Find(top.Bases[0], top.Outer ?? top) is var first && (first == null || first.Runtime && first.Kind != "interface")) continue;
            foreach (var mem in Methods(t))
            {
                if (!mem.Has("override") || !(mem.Name == "hashCode" && mem.Params.Count == 0 || mem.Name == "equals" && mem.Params.Count == 1)) continue;
                if (chain.Skip(1).SelectMany(Methods).Any(x => x.Name == mem.Name && x.Params.Count == mem.Params.Count)) continue;
                mem.Owner.File.Edits.Add((mem.ModAt("override"), 8, "virtual"));
                mem.Mods.RemoveAll(x => x.Word == "override");
                mem.Mods.Add(("virtual", -1));
            }
        }

        foreach (var t in w.All.Where(t => t.Kind == "class"))
        {
            var chain = w.Chain(t);
            if (chain.Count < 2) continue;
            var root = chain[^1];
            if (root.Bases.Count == 0 || World.Strip(root.Bases[0]) != "Exception") continue;
            if (!HasStandardCtors(root)) continue;
            var ctors = t.Members.Where(c => c.IsCtor && !c.Has("static")).ToList();
            var sb = new StringBuilder();
            void Add(string[] types, string decl, string args)
            {
                if (ctors.Any(c => c.Params.Count == types.Length && c.Params.Select(p => World.Strip(p.Type)).SequenceEqual(types))) return;
                if (types.Length == 1 && ctors.Any(c => c.Params.Count == 1 && c.Params[0].Type == "object")) return;
                sb.Append($"\n[ApexSharpGenerated] public {t.Name}({decl}) : base({args}) {{ }}");
            }

            Add(Array.Empty<string>(), "", "");
            Add(new[] { "string" }, "string message", "message");
            Add(new[] { "Exception" }, "Exception e", "e");
            Add(new[] { "string", "Exception" }, "string message, Exception e", "message, e");
            if (sb.Length > 0) t.File.Edits.Add((t.Open + 1, 0, sb.ToString()));
        }
    }

    private static bool HasStandardCtors(TypeDecl t) =>
        t.Members.Any(c => c.IsCtor && c.Params.Count == 2 && c.Params[0].Type == "string" && c.Params[1].Type == "Exception");

    private static void SetAccess(Member mem, string access)
    {
        var old = mem.Access;
        if (old == access) return;
        if (old == null) mem.Owner.File.Edits.Add((mem.Start, 0, access + " "));
        else mem.Owner.File.Edits.Add((mem.ModAt(old), old.Length, access));
        mem.Mods.RemoveAll(x => x.Word == old);
        mem.Mods.Add((access, -1));
    }

    private static void FixOverrides(World w)
    {
        var sigs = new Dictionary<Member, string>();
        string S(Member x) => sigs.TryGetValue(x, out var s) ? s : sigs[x] = Sig(w, x);
        var families = new Dictionary<Member, List<Member>>();

        var ordered = w.All.Where(t => t.Kind == "class");
        if (privateVirtuals is { Count: > 0 }) ordered = ordered.OrderBy(t => w.Chain(t).Count).ToList();
        foreach (var t in ordered)
        {
            var chain = w.Chain(t);
            if (chain.Count < 2) continue;
            foreach (var mem in Methods(t))
            {
                if (mem.Has("static")) continue;
                // Older Apex implements abstract methods without the override keyword.
                if (!mem.Has("override") && !mem.Has("virtual") && mem.Body >= 0 && mem.Name != "toString" &&
                    chain.Skip(1).SelectMany(Methods).FirstOrDefault(x => x.Name == mem.Name && x.Params.Count == mem.Params.Count && S(x) == S(mem)) is { } abs && ((abs.Has("abstract") && !abs.Has("override")) ||
                        // Private virtual and abstract methods are overridden implicitly at any depth.
                        ((abs.Has("virtual") || abs.Has("override") || abs.Has("abstract")) && privateVirtuals?.Contains(mem.Name) == true &&
                            chain.Skip(1).SelectMany(Methods).Any(x => x.Name == mem.Name && S(x) == S(mem) && (x.Has("virtual") || x.Has("abstract"))))))
                {
                    mem.Owner.File.Edits.Add((mem.TypeAt, 0, "override "));
                    mem.Mods.Add(("override", -1));
                }
                var isToString = mem.Name == "toString" && mem.Params.Count == 0;
                if (!mem.Has("override") && !isToString) continue;
                Member parent = null, root = null;
                foreach (var b in chain.Skip(1))
                {
                    var hit = Methods(b).FirstOrDefault(x => x.Name == mem.Name && x.Params.Count == mem.Params.Count && S(x) == S(mem));
                    if (hit == null) continue;
                    parent ??= hit;
                    root = hit;
                    if (!hit.Has("override") && !(isToString && !hit.Has("virtual") && !hit.Has("abstract"))) break;
                }

                if (parent == null) continue;
                if (isToString && !mem.Has("override"))
                {
                    // The earlier pass drops `override` from every toString.
                    if (!root.Has("virtual") && !root.Has("abstract")) continue;
                    mem.Owner.File.Edits.Add((mem.TypeAt, 0, "override "));
                }
                else if (!root.Has("virtual") && !root.Has("abstract") && !root.Has("override") && root.Body >= 0)
                {
                    root.Owner.File.Edits.Add((root.TypeAt, 0, "virtual "));
                    root.Mods.Add(("virtual", -1));
                }

                if (mem.Name == "start" && mem.Params.Count == 1 && parent.Type == "object" && mem.Type != "object" && mem.Params[0].Type.EndsWith("BatchableContext"))
                {
                    mem.Owner.File.Edits.Add((mem.TypeAt, mem.TypeLen, "object"));
                    mem.Type = "object";
                }

                var want = w.Canon(parent.Type, parent.Owner);
                var have = w.Canon(mem.Type, mem.Owner);
                if (want != have)
                {
                    // `return null` in one override must not split the family's return type.
                    if (want + "?" == have) mem.Owner.File.Edits.Add((mem.TypeAt, mem.TypeLen, parent.Type));
                    else if (have + "?" == want) mem.Owner.File.Edits.Add((mem.TypeAt, mem.TypeLen, parent.Type));
                    else if (want.Replace("?", "") == have.Replace("?", "")) mem.Owner.File.Edits.Add((mem.TypeAt, mem.TypeLen, w.Qualify(parent.Type, parent.Owner)));
                    // The same spelling can name a nested type of the base class's outer class.
                    else if (Regex.Replace(mem.Type, @"\s+", "") == Regex.Replace(parent.Type, @"\s+", "")) mem.Owner.File.Edits.Add((mem.TypeAt, mem.TypeLen, w.Qualify(parent.Type, parent.Owner)));
                }

                if (!families.TryGetValue(root, out var fam)) families[root] = fam = new List<Member> { root };
                if (!fam.Contains(parent)) fam.Add(parent);
                fam.Add(mem);
            }
        }

        // Apex lets an override widen access; C# needs one access level for the whole family.
        foreach (var fam in families.Values)
        {
            var levels = fam.Select(x => x.Access ?? "public").Distinct().ToList();
            if (levels.Count < 2) continue;
            var widest = levels.Contains("public") ? "public" : levels.Contains("internal") ? "internal" : "protected";
            foreach (var x in fam) SetAccess(x, widest);
        }
    }

    private static bool Related(World w, string a, string b)
    {
        if (a == b) return true;
        if (a == "void" || b == "void") return false;
        if (a == "object" || b == "object") return true;
        if (a.TrimEnd('?') == b.TrimEnd('?')) return true;
        if ((a == "string" && b == "ID") || (a == "ID" && b == "string")) return true;
        var nums = new[] { "int", "long", "decimal", "double" };
        if (nums.Contains(a.TrimEnd('?')) && nums.Contains(b.TrimEnd('?'))) return true;
        int ga = a.IndexOf('<'), gb = b.IndexOf('<');
        if (ga > 0 || gb > 0)
        {
            if (ga < 0 || gb < 0 || a.Substring(0, ga) != b.Substring(0, gb)) return false;
            if (a.Substring(0, ga) is not ("List" or "Set" or "Map")) return false;
            var ia = a.Substring(ga + 1, a.Length - ga - 2);
            var ib = b.Substring(gb + 1, b.Length - gb - 2);
            var pa = Split(ia, 0, ia.Length, true);
            var pb = Split(ib, 0, ib.Length, true);
            return pa.Count == pb.Count && pa.Zip(pb).All(z => Related(w, Slice(ia, z.First), Slice(ib, z.Second)));
        }

        bool Obj(string s) => s == "SObject" || w.SObjects.Contains(s);
        if ((a == "SObject" && Obj(b)) || (b == "SObject" && Obj(a))) return true;
        if (w.Types.TryGetValue(a, out var ta) && w.Types.TryGetValue(b, out var tb))
            return Derives(w, ta, tb) || Derives(w, tb, ta);
        return false;
    }

    private static bool Derives(World w, TypeDecl a, TypeDecl b) =>
        a.Kind == "interface" ? w.Interfaces(a, true).Contains(b) : w.Chain(a).Contains(b) || w.Interfaces(a, false).Contains(b);

    private static string Convert(World w, string expr, string from, string to, string toText)
    {
        if (from == to || to == "object" || Wide7CCompat.IterableServesList(to, from)) return expr;
        if (w.Types.TryGetValue(from, out var a) && w.Types.TryGetValue(to, out var b))
        {
            if (Derives(w, a, b)) return expr;
            if (Derives(w, b, a)) return $"({toText}){expr}";
        }

        return $"{Rt}ApexStructure.Convert<{toText}>({expr})";
    }

    // An abstract Apex class may leave interface methods to its subclasses.
    private static void DeclareMissingAbstracts(World w)
    {
        foreach (var t in w.All.Where(t => t.Kind == "class" && t.Bases.Count > 0 && Regex.IsMatch(t.Header, @"\babstract\b")))
        {
            var chain = w.Chain(t);
            var top = chain[^1];
            if (top.Bases.Count > 0 && w.Find(top.Bases[0], top.Outer ?? top) is var first && (first == null || first.Runtime && first.Kind != "interface")) continue;
            var impls = chain.SelectMany(Methods).ToList();
            var inherited = chain.Count > 1 ? w.Interfaces(chain[1], false) : new List<TypeDecl>();
            var subs = w.All.Where(d => d != t && d.Kind == "class" && w.Chain(d).Contains(t)).ToList();
            var done = new HashSet<string>();
            var sb = new StringBuilder();
            foreach (var iface in w.Interfaces(t, true))
            {
                if (iface.Runtime && !inherited.Contains(iface) && iface.Name is "Schedulable" or "Queueable")
                {
                    var ctx = iface.Name + "Context";
                    bool IsExec(Member x) => x.Name == "execute" && x.Params.Count == 1 && x.Params[0].Type.EndsWith(ctx);
                    if (impls.Any(IsExec)) continue;
                    var execs = subs.SelectMany(Methods).Where(x => IsExec(x) && !x.Has("static") && x.Body >= 0).ToList();
                    if (execs.Count == 0) continue;
                    sb.Append($"\npublic abstract void execute({Rt}{ctx} __a0);");
                    foreach (var h in execs)
                    {
                        if (h.Has("virtual")) h.Owner.File.Edits.Add((h.ModAt("virtual"), 7, ""));
                        SetAccess(h, "public");
                    }

                    continue;
                }

                if (iface.Runtime || inherited.Contains(iface)) continue;
                foreach (var req in Methods(iface))
                {
                    if (req.Has("static") || req.Body >= 0 || impls.Any(x => x.Name == req.Name && x.Params.Count == req.Params.Count)) continue;
                    if (req.Params.Count == 0 && req.Name is "toString" or "hashCode" && !subs.Any(d => Methods(d).Any(x => x.Name == req.Name && x.Params.Count == 0))) continue;
                    if (!done.Add(Sig(w, req))) continue;
                    var hits = subs.SelectMany(Methods).Where(x => x.Name == req.Name && x.Params.Count == req.Params.Count && !x.Has("static") && x.Body >= 0).ToList();
                    if (hits.Count == 0 && subs.Count > 0 || hits.Any(x => Sig(w, x) != Sig(w, req))) continue;
                    var ret = w.Qualify(req.Type, iface);
                    var decl = string.Join(", ", req.Params.Select((p, i) => $"{w.Qualify(p.Type, iface)} __a{i}"));
                    sb.Append($"\npublic abstract {ret} {req.Name}({decl});");
                    foreach (var h in hits)
                    {
                        if (w.Canon(h.Type, h.Owner) != w.Canon(req.Type, iface)) h.Owner.File.Edits.Add((h.TypeAt, h.TypeLen, ret));
                        if (h.Has("virtual")) h.Owner.File.Edits.Add((h.ModAt("virtual"), 7, ""));
                        SetAccess(h, "public");
                    }
                }
            }

            if (sb.Length > 0) t.File.Edits.Add((t.Close, 0, sb.Append('\n').ToString()));
        }
    }

    private static void BridgeInterfaces(World w)
    {
        var sigs = new Dictionary<Member, string>();
        string S(Member x) => sigs.TryGetValue(x, out var s) ? s : sigs[x] = x.Name.ToLowerInvariant() + Sig(w, x)[x.Name.Length..];
        foreach (var t in w.All.Where(t => t.Kind == "class" && t.Bases.Count > 0))
        {
            var ifaces = w.Interfaces(t, true);
            if (ifaces.Count == 0) continue;
            var chain = w.Chain(t);
            var inherited = chain.Count > 1 ? w.Interfaces(chain[1], false) : new List<TypeDecl>();
            var impls = chain.SelectMany(Methods).ToList();
            var body = t.File.Mask.Substring(t.Open, t.Close - t.Open);
            var sb = new StringBuilder();
            foreach (var iface in ifaces)
            {
                foreach (var req in Methods(iface))
                {
                    if (req.Has("static")) continue;
                    var same = impls.Where(x => x.Name == req.Name && x.Params.Count == req.Params.Count).ToList();
                    // Apex method names ignore case; an implementation spelled differently needs a bridge.
                    if (same.Count == 0 && !iface.Runtime) same = impls.Where(x => !x.Has("static") && x.Params.Count == req.Params.Count && string.Equals(x.Name, req.Name, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (same.Count == 0) continue;
                    var exact = same.FirstOrDefault(x => S(x) == S(req) && !x.Has("static")) ?? same.FirstOrDefault(x => S(x) == S(req));
                    var want = w.Canon(req.Type, iface);
                    if (exact != null && !exact.Has("static") && exact.Name == req.Name && w.Canon(exact.Type, exact.Owner) == want)
                    {
                        if (exact.Access is "protected" or "private" or "internal" && !exact.Has("override") && exact.ModAt(exact.Access) >= 0)
                        {
                            SetAccess(exact, "public");
                            foreach (var d in w.All.Where(d => d != exact.Owner && w.Chain(d).Contains(exact.Owner)))
                                foreach (var o in Methods(d).Where(o => o.Has("override") && S(o) == S(exact) && o.Access != null && o.ModAt(o.Access) >= 0)) SetAccess(o, "public");
                        }

                        continue;
                    }

                    // An interface the base class already implements keeps the base mapping.
                    if (inherited.Contains(iface) && (exact == null || exact.Owner != t || exact.Has("override"))) continue;
                    var impl = exact;
                    if (impl == null)
                    {
                        var fits = same.Where(x => !x.Has("static") && x.Params.Select((p, i) => Related(w, w.Canon(p.Type, x.Owner), w.Canon(req.Params[i].Type, iface))).All(v => v)).ToList();
                        if (fits.Count == 0 && !(!iface.Runtime && req.Params.Count == 1 && same.Any(x => !x.Has("static") && Wide7CCompat.IterableServesList(w.Canon(x.Params[0].Type, x.Owner), w.Canon(req.Params[0].Type, iface))))) continue;
                        impl = (iface.Runtime || req.Params.Count != 1 ? null : same.FirstOrDefault(x => !x.Has("static") && Wide7CCompat.IterableServesList(w.Canon(x.Params[0].Type, x.Owner), w.Canon(req.Params[0].Type, iface)))) ?? fits[0];
                    }

                    var have = w.Canon(impl.Type, impl.Owner);
                    if (!Related(w, have, want)) continue;
                    var iname = iface.Runtime ? Rt + iface.Name : iface.Qualified;
                    if (body.Contains(iface.Name + "." + req.Name + "(")) continue;
                    string Q(string type) => iface.Runtime ? w.Qualify(type, null) : w.Qualify(type, iface);
                    var decl = string.Join(", ", req.Params.Select((p, i) => $"{Q(p.Type)} __a{i}"));
                    var args = string.Join(", ", req.Params.Select((p, i) => Convert(w, "__a" + i, w.Canon(p.Type, iface), w.Canon(impl.Params[i].Type, impl.Owner), w.Qualify(impl.Params[i].Type, impl.Owner))));
                    var call = $"{(impl.Has("static") ? impl.Owner.Qualified : "this")}.{impl.Name}({args})";
                    var ret = Q(req.Type);
                    var stmt = want == "void" ? call + ";" : "return " + Convert(w, call, have, want, ret) + ";";
                    sb.Append($"\n{ret} {iname}.{req.Name}({decl}) {{ {stmt} }}");
                }
            }

            if (sb.Length > 0) t.File.Edits.Add((t.Close, 0, sb.Append('\n').ToString()));
        }
    }

    // ---------- instance getSObjectType ----------

    private static readonly Regex GetTypeRx = new(@"(?<safe>\?)?\s*\.\s*getSObjectType\s*\(\s*\)");

    private static void FixSObjectType(Src f, World w)
    {
        if (!f.Code.Contains("getSObjectType")) return;
        var m = f.Mask;
        foreach (Match x in GetTypeRx.Matches(m))
        {
            var end = Prev(m, x.Index - 1) + 1;
            var start = ReceiverStart(m, end - 1);
            if (start < 0 || start >= end) continue;
            var recv = m.Substring(start, end - start);
            if (recv is "this" or "base" or "null") continue;
            if (Regex.IsMatch(recv, @"^[\w.:]+$"))
            {
                var head = recv.Split('.')[0];
                var simple = World.Strip(recv);
                var scope = Innermost(f, x.Index);
                if (w.SObjects.Contains(simple) || w.Find(simple, scope) != null || w.Find(recv, scope) != null) continue;
                if (head == "global" || recv.StartsWith("Apex.") || recv.StartsWith("Schema.") || recv.StartsWith("System.")) continue;
                if (char.IsUpper(head[0]) && recv.Contains('.') && w.Find(head, scope) != null) continue;
            }

            var safe = x.Groups["safe"].Success;
            if (safe)
            {
                // Wrapping would end the null-conditional chain early.
                var after = At(m, Next(m, x.Index + x.Length));
                if (after is '.' or '?' or '[') continue;
            }

            f.Edits.Insert(0, (start, 0, $"{Rt}ApexStructure.{(safe ? "SObjectTypeOrNull" : "SObjectTypeOf")}("));
            f.Edits.Add((end, x.Index + x.Length - end, ")"));
        }
    }

    private static int ReceiverStart(string m, int i)
    {
        var start = -1;
        while (i >= 0)
        {
            var c = m[i];
            if (c is ')' or ']' or '}')
            {
                var o = FindOpen(m, i);
                if (o < 0) return -1;
                if (c == '}' && !IsInitializer(m, o)) return -1;
                start = o;
                var p = Prev(m, o - 1);
                var pc = At(m, p);
                if (c == ')' && !(Id(pc) || pc is ')' or ']' or '>')) return start;
                if (c == ')' && Id(pc) && WordBefore(m, o) is "return" or "in" or "else" or "case" or "throw" or "when" or "is" or "as") return start;
                if (pc == '>') { var g = GenericOpen(m, p); if (g < 0) return -1; i = g - 1; continue; }
                i = p;
                continue;
            }

            if (Id(c))
            {
                var s = i;
                while (s > 0 && Id(m[s - 1])) s--;
                if (s > 0 && m[s - 1] == '@') s--;
                start = s;
                var p = Prev(m, s - 1);
                if (At(m, p) == '.')
                {
                    if (At(m, p - 1) == '?') return -1;
                    i = Prev(m, p - 1);
                    continue;
                }

                if (At(m, p) == ':' && At(m, p - 1) == ':') { i = p - 2; continue; }
                if (WordBefore(m, s) == "new") return Prev(m, s - 1) - 2;
                return start;
            }

            return start;
        }

        return start;
    }
}
