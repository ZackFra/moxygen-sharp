using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Covariant collections, custom iterators, indirect Comparable and Type.forName for user Apex.
internal static partial class CovarianceSupport
{
    private const string Rt = "global::Apex.System.";
    private const string Cov = Rt + "ApexCovariance.";
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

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

    // ---------- model ----------

    private sealed class RuntimeModel
    {
        public HashSet<string> SObjects = new(StringComparer.Ordinal);
        public HashSet<string> Types = new(StringComparer.Ordinal);
        public HashSet<string> Interfaces = new(StringComparer.Ordinal);
        public Dictionary<string, string> Bases = new(StringComparer.Ordinal);
    }

    private static readonly Lazy<RuntimeModel> Runtime = new(() =>
    {
        var model = new RuntimeModel();
        var asm = typeof(CovarianceSupport).Assembly;
        foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith("RtSrc.", StringComparison.Ordinal)))
        {
            using var reader = new StreamReader(asm.GetManifestResourceStream(res));
            var text = reader.ReadToEnd();
            foreach (Match c in Regex.Matches(text, @"\bclass (\w+)\s*:\s*(?:Apex\.System\.)?SObject\b")) model.SObjects.Add(c.Groups[1].Value);
            foreach (Match c in Regex.Matches(text, @"^public (?:(?:static|sealed|abstract|partial|readonly) )*(class|enum|struct|interface) (\w+)(?:\s*:\s*(\w+))?", RegexOptions.Multiline))
            {
                var n = c.Groups[2].Value;
                model.Types.Add(n);
                if (c.Groups[1].Value == "interface") model.Interfaces.Add(n);
                if (c.Groups[3].Success && c.Groups[1].Value == "class") model.Bases.TryAdd(n, c.Groups[3].Value);
            }
        }

        return model;
    });

    private sealed class World
    {
        public Dictionary<string, TypeDecl> Types = new(StringComparer.Ordinal);
        public List<TypeDecl> All = new();
        public HashSet<string> CallNames = new(StringComparer.Ordinal);
        public HashSet<string> RecordCallNames = new(StringComparer.Ordinal);
        public Dictionary<string, List<Member>> ByName = new(StringComparer.Ordinal);

        public World(IEnumerable<Src> files)
        {
            foreach (var f in files)
                foreach (var t in f.Types)
                {
                    All.Add(t);
                    Types[t.Qualified] = t;
                }

            foreach (var t in All)
                foreach (var m in t.Members)
                {
                    if (m.Name == null || !m.IsMethod) continue;
                    var key = m.IsCtor ? t.Name : m.Name;
                    if (!ByName.TryGetValue(key, out var list)) ByName[key] = list = new();
                    list.Add(m);
                    if (m.Params.Any(p => IsTarget(Canon(p.Type, t)))) CallNames.Add(key);
                    if (m.Params.Any(p => Canon(p.Type, t) is { } pt && pt.Contains("__") && IsRecord(pt))) RecordCallNames.Add(key);
                }
        }

        public TypeDecl Find(string type, TypeDecl scope)
        {
            if (string.IsNullOrEmpty(type) || type.Contains('<')) return null;
            for (var s = scope; s != null; s = s.Outer)
            {
                if (Types.TryGetValue(s.Qualified + "." + type, out var n)) return n;
                if (s.Name == type) return s;
            }

            for (var s = scope; s != null; s = s.Outer)
            {
                var b = Base(s);
                for (var k = 0; b != null && k < 10; k++, b = Base(b))
                    if (Types.TryGetValue(b.Qualified + "." + type, out var n)) return n;
            }

            return Types.TryGetValue(type, out var t) ? t : null;
        }

        public TypeDecl Direct(TypeDecl t, string name)
        {
            for (var s = t.Outer; s != null; s = s.Outer)
            {
                if (Types.TryGetValue(s.Qualified + "." + name, out var n)) return n;
                if (s.Name == name) return s;
            }

            return Types.TryGetValue(name, out var d) ? d : null;
        }

        public TypeDecl Base(TypeDecl t)
        {
            if (t.Kind != "class" || t.Bases.Count == 0) return null;
            var b = Direct(t, t.Bases[0]);
            return b != null && b.Kind == "class" && b != t ? b : null;
        }

        public List<TypeDecl> Chain(TypeDecl t)
        {
            var list = new List<TypeDecl>();
            for (var c = t; c != null && !list.Contains(c); c = Base(c)) list.Add(c);
            return list;
        }

        // Every supertype name, user types qualified and runtime types stripped.
        public HashSet<string> Supers(TypeDecl t)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            void Walk(TypeDecl c)
            {
                foreach (var b in c.Bases)
                {
                    var d = Direct(c, b);
                    if (d == null) { seen.Add(Strip(Regex.Replace(b, @"\s+", ""))); continue; }
                    if (seen.Add(d.Qualified)) Walk(d);
                }
            }

            Walk(t);
            return seen;
        }

        public string Canon(string type, TypeDecl scope)
        {
            if (string.IsNullOrWhiteSpace(type)) return null;
            type = Regex.Replace(type, @"\s+", "");
            var g = type.IndexOf('<');
            if (g > 0 && type.EndsWith(">"))
            {
                var inner = type.Substring(g + 1, type.Length - g - 2);
                var head = Strip(type.Substring(0, g));
                if (head == "QueryList") head = "List";
                return head + "<" + string.Join(",", Split(inner, 0, inner.Length, true).Select(p => Canon(Slice(inner, p), scope))) + ">";
            }

            if (type == "QueryRows") return "List<SObject>";
            var d = Find(type, scope);
            return d != null ? d.Qualified : Strip(type);
        }

        public bool IsRecord(string t) =>
            !Types.ContainsKey(t) && (Runtime.Value.SObjects.Contains(t) || CatalogSchemaSupport.IsGenerated(t) || Regex.IsMatch(t, @"^\w+__(c|mdt|e|b|x|kav|ka|Share|History|Feed|ChangeEvent)$"));

        public bool Widens(string from, string to)
        {
            if (from == null || to == null) return false;
            if (from == to || to == "object") return true;
            if (to == "SObject") return IsRecord(from);
            if ((from == "ID" && to == "string") || (from == "string" && to == "ID")) return true;
            string a = from.TrimEnd('?'), b = to.TrimEnd('?');
            if (a == b) return true;
            int ra = Rank(a), rb = Rank(b);
            if (ra > 0 && rb > 0) return ra <= rb || (ra >= 3 && rb >= 3);
            if (IsColl(from) && IsColl(to)) return CanUp(from, to);
            if (Types.TryGetValue(from, out var d))
            {
                var supers = Supers(d);
                if (supers.Contains(to)) return true;
                return to == "Exception" && supers.Any(s => s.EndsWith("Exception") && !Types.ContainsKey(s));
            }

            for (var k = 0; k < 8 && Runtime.Value.Bases.TryGetValue(from, out var up); k++, from = up)
                if (up == to) return true;
            return false;
        }

        public bool CanUp(string from, string to)
        {
            if (IsSeq(to, "Iterable") && (IsSeq(from, "List") || IsSeq(from, "Set") || IsSeq(from, "Iterable")))
                return Args(from)[0] != Args(to)[0] && Widens(Args(from)[0], Args(to)[0]);
            if (IsSeq(to, "Iterator") && IsSeq(from, "Iterator")) return Args(from)[0] != Args(to)[0] && Widens(Args(from)[0], Args(to)[0]);
            if (!IsColl(from) || !IsColl(to) || Head(from) != Head(to)) return false;
            var a = Args(from);
            var b = Args(to);
            if (a.Count != b.Count) return false;
            if (a.Count == 2 && a[0] != b[0]) return false;
            return Widens(a[^1], b[^1]);
        }

        public List<Member> Lookup(TypeDecl t, string name, bool method)
        {
            var found = new List<Member>();
            if (t == null) return found;
            var owners = Chain(t);
            foreach (var s in Supers(t)) if (Types.TryGetValue(s, out var d) && !owners.Contains(d)) owners.Add(d);
            foreach (var o in owners)
            {
                var hits = o.Members.Where(m => m.Name == name && m.IsMethod == method && !m.IsCtor).ToList();
                if (!method && hits.Count > 0) return hits;
                found.AddRange(hits);
            }

            return found;
        }
    }

    private static int Rank(string t) => t switch { "int" => 1, "long" => 2, "double" => 3, "decimal" => 4, _ => 0 };

    private static string Strip(string type)
    {
        foreach (var pre in new[] { "global::Apex.System.", "global::Apex.SObjects.", "Apex.System.", "Apex.SObjects.", "System.", "Schema." })
            if (type.StartsWith(pre, StringComparison.Ordinal))
            {
                var rest = type.Substring(pre.Length);
                if (pre == "Schema." && rest is "PicklistEntry" or "FieldSet" or "FieldSetMember") return type;
                return rest;
            }

        return type;
    }

    private static string Head(string t) { var g = t?.IndexOf('<') ?? -1; return g > 0 ? t.Substring(0, g) : t; }
    private static bool IsColl(string t) => t != null && (t.StartsWith("List<", StringComparison.Ordinal) || t.StartsWith("Map<", StringComparison.Ordinal)) && t.EndsWith(">");
    private static bool IsSeq(string t, string head) => t != null && t.StartsWith(head + "<", StringComparison.Ordinal) && t.EndsWith(">");
    private static bool IsTarget(string t) => IsColl(t) || IsSeq(t, "Iterable") || IsSeq(t, "Iterator");
    private static bool IsSource(string t) => IsColl(t) || IsSeq(t, "Set") || IsSeq(t, "Iterable") || IsSeq(t, "Iterator");
    private static List<string> Args(string t)
    {
        var g = t.IndexOf('<');
        var inner = t.Substring(g + 1, t.Length - g - 2);
        return Split(inner, 0, inner.Length, true).Select(p => Slice(inner, p)).ToList();
    }

    private static string Spell(string canon) =>
        Regex.Replace(canon, @"(?<![\w.:])(List|Map|Set|Iterable|Iterator|SObject|ID|Date|Datetime|Time|Blob|Type|Exception)(?![\w.])", Rt + "$1");

    // ---------- entry ----------

    public static void Postprocess(IEnumerable<TranspileResult> results, string ns)
    {
        if (string.Equals(ns, "Moxygen", StringComparison.OrdinalIgnoreCase)) return;
        var files = results.Where(r => r.Success).Select(r => r.OutputPath).Distinct().Select(f => new Src(f, File.ReadAllText(f), false)).ToList();
        var original = files.ToDictionary(f => f.Path, f => f.Code);

        var w = new World(files);
        FixScopes(w);
        foreach (var f in files) f.Flush();
        w = new World(files);
        FixDeclarations(w);
        foreach (var f in files) f.Flush();
        w = new World(files);
        foreach (var f in files)
        {
            foreach (var t in f.Types.Where(t => t.Kind == "class"))
                foreach (var m in t.Members)
                {
                    if (m.Name == null && m.Body >= 0 && m.Header.Trim() is not ("" or "static")) continue;
                    new Body(w, f, t, m).Run();
                }

            f.Flush();
        }

        foreach (var f in files)
            if (f.Code != original[f.Path]) File.WriteAllText(f.Path, f.Code);
    }

    // ---------- declarations ----------

    private static void FixDeclarations(World w)
    {
        foreach (var t in w.All)
        {
            var f = t.File;
            // Nested abstract classes are emitted without an access modifier.
            if (t.Outer != null && !Regex.IsMatch(t.Header.Substring(0, t.NameAt - t.Start), @"\b(public|private|protected|internal)\b"))
                f.Edits.Add((t.Start, 0, "public "));
            if (t.Kind != "class" || t.Bases.Count == 0) continue;

            var chain = w.Chain(t);
            var direct = chain.Any(c => c.Bases.Any(b => Strip(b) == "Comparable" && w.Direct(c, b) == null));
            if (!direct && w.Supers(t).Contains("Comparable") && !(chain.Count > 1 && w.Supers(chain[1]).Contains("Comparable")))
                f.Edits.Add((t.Start, 0, "[" + Rt + "ApexIndirectComparableAttribute] "));

            bool IsIter(TypeDecl c, string b) => Head(Strip(b)) == "Iterator" && (b.Contains('<') || w.Direct(c, Strip(b)) == null);
            var iter = t.Bases.FirstOrDefault(b => IsIter(t, b));
            var root = chain[^1];
            var inherits = iter == null && root != t && root.Bases.Any(b => IsIter(root, b));
            if (iter == null && !inherits) continue;
            if (iter != null && t.Bases[0] != iter)
            {
                var from = t.NameAt + t.Name.Length;
                var colon = f.Mask.IndexOf(':', from);
                f.Edits.Add((colon + 1, t.Open - colon - 1, " " + string.Join(", ", new[] { iter }.Concat(t.Bases.Where(b => b != iter))) + "\n"));
            }

            foreach (var m in t.Members.Where(m => m.IsMethod && m.Params.Count == 0 && m.Name is "hasNext" or "next" && !m.Has("override") && !m.Has("static")))
            {
                if (m.Has("virtual")) f.Edits.Add((m.ModAt("virtual"), 7, "override"));
                else f.Edits.Add((m.TypeAt, 0, "override "));
            }
        }
    }

    // ---------- bodies ----------

    private const string Gen = @"(?:(?:global::)?Apex\.System\.)?(?:List|Map)<(?:[\w.?\s,:]|<(?<d>)|>(?<-d>))+>(?(d)(?!))";
    private static readonly Regex LocalRx = new(@"(?<![\w.@:])(?<type>[A-Za-z_][\w.:]*(?:<(?:[\w.?\s,:]|<(?<d>)|>(?<-d>))+>(?(d)(?!)))?\??)\s+(?<name>@?[A-Za-z_]\w*)\s*(?==(?![=>])|;|,|\)|\bin\b)");
    private static readonly Regex CastRx = new(@"\(\s*(?<type>" + Gen + @")\s*\)");
    private static readonly Regex IterCastRx = new(@"\(\s*(?<type>(?:(?:global::)?Apex\.System\.)?Iterator<(?:[\w.?\s,:]|<(?<d>)|>(?<-d>))+>(?(d)(?!)))\s*\)");
    private static readonly Regex IsRx = new(@"(?<=[\w)\]\s])is\s+(?<type>" + Gen + @")");
    private static readonly Regex CallRx = new(@"(?<![\w@])(?<name>@?[A-Za-z_]\w*)\s*\(");
    private static readonly Regex AssignRx = new(@"(?<![\w@])(?<lhs>(?:this\s*\.\s*)?@?[A-Za-z_]\w*(?:\s*\.\s*@?[A-Za-z_]\w*)*)\s*(?<op>\?\?)?=(?![=>])");
    private static readonly Regex ReturnRx = new(@"(?<![\w.])return\s+");
    private static readonly Regex ForNameRx = new(@"(?<![\w.:])(?:(?:global::)?Apex\.System\.|System\.)?Type\s*\.\s*forName\s*(?=\()");
    private static readonly Regex LegacyRx = new(@"(?<![\w.:])ApexLists\.(?<fn>AsObjectList|IsList)\s*\(");
    private static readonly HashSet<string> NotTypes = new() { "return", "new", "else", "case", "in", "is", "as", "throw", "goto", "out", "ref", "await", "yield", "using", "var", "const", "default", "when" };
    private static readonly HashSet<string> NotCalls = new() { "if", "while", "for", "foreach", "switch", "catch", "return", "typeof", "nameof", "sizeof", "default", "when", "using", "lock" };

    // Setup objects whose ApiName field collides with SObject.ApiName.
    private static readonly HashSet<string> ApiNameOwners = new() { "OpportunityStage", "LeadStatus", "CaseStatus", "TaskStatus", "TaskPriority", "ContractStatus", "OrderStatus", "FlowDefinitionView" };

    private sealed class Body
    {
        private readonly World w;
        private readonly Src f;
        private readonly TypeDecl t;
        private readonly Member mem;
        private readonly string m, code;
        private readonly List<(string Name, string Type, int At)> locals = new();
        private readonly List<(int Start, int End, string Open, int Cut, string Close)> wraps = new();
        private int from, to;

        public Body(World w, Src f, TypeDecl t, Member mem)
        {
            this.w = w; this.f = f; this.t = t; this.mem = mem;
            m = f.Mask; code = f.Code;
        }

        public void Run()
        {
            if (mem.Body >= 0) { from = mem.IsCtor ? mem.ParenEnd + 1 : mem.Body + 1; to = mem.BodyEnd; }
            else if (!mem.IsMethod)
            {
                var eq = mem.Header.IndexOf('=');
                if (eq < 0) return;
                from = mem.Start + eq + 1; to = mem.End;
            }
            else return;

            foreach (var p in mem.Params) locals.Add((p.Name, w.Canon(p.Type, t), -1));
            var text = m.Substring(from, to - from);
            foreach (Match l in LocalRx.Matches(text))
            {
                var type = l.Groups["type"].Value;
                var name = l.Groups["name"].Value;
                if (NotTypes.Contains(type) || name is "in" or "is" or "as") continue;
                var at = from + l.Index;
                if (WordBefore(m, at) is "new" or "case" or "is") continue;
                locals.Add((name, w.Canon(type, t), from + l.Groups["name"].Index));
            }

            if (mem.IsProperty) locals.Add(("value", w.Canon(mem.Type, t), -1));

            foreach (Match x in ForNameRx.Matches(text))
                if (w.Find("Type", t) == null || x.Value.Contains("Apex.System"))
                    wraps.Add((from + x.Index, from + x.Index + x.Length, Rt + "ApexReflection.ForName", x.Length, ""));

            foreach (Match x in LegacyRx.Matches(text))
            {
                var s = from + x.Index;
                var open = s + x.Length - 1;
                var close = SourceScanner.FindClose(m, open);
                if (close < 0) continue;
                wraps.Add((s, close + 1, Cov + (x.Groups["fn"].Value == "IsList" ? "Is" : "Cast") + "<" + Spell("List<object>") + ">(", x.Length, ""));
            }

            foreach (Match x in CastRx.Matches(text))
            {
                var s = from + x.Index;
                var before = At(m, Prev(m, s - 1));
                if ((Id(before) && WordBefore(m, s) is not ("return" or "in" or "else")) || before is ']' ) continue;
                var a = Next(m, s + x.Length);
                var e = OperandEnd(a);
                if (e <= a) continue;
                var target = w.Canon(x.Groups["type"].Value, t);
                if (Infer(a, e) == target) continue;
                wraps.Add((s, e, Cov + "Cast<" + Spell(target) + ">(", a - s, ")"));
            }

            if (text.Contains("Iterator<"))
                foreach (Match x in IterCastRx.Matches(text))
                {
                    var s = from + x.Index;
                    var before = At(m, Prev(m, s - 1));
                    if ((Id(before) && WordBefore(m, s) is not ("return" or "in" or "else")) || before is ']') continue;
                    var a = Next(m, s + x.Length);
                    var e = OperandEnd(a);
                    if (e <= a) continue;
                    var target = w.Canon(x.Groups["type"].Value, t);
                    if (Infer(a, e) == target) continue;
                    wraps.Add((s, e, Cov + "UpIterator<" + Spell(Args(target)[0]) + ">(", a - s, ")"));
                }

            foreach (Match x in IsRx.Matches(text))
            {
                var s = from + x.Index;
                var after = Next(m, s + x.Length);
                if (Id(At(m, after)) && WordAt(m, after) is not ("and" or "or")) continue;
                var a = OperandStart(s);
                if (a < 0) continue;
                var target = w.Canon(x.Groups["type"].Value, t);
                wraps.Add((a, s + x.Length, Cov + "Is<" + Spell(target) + ">(", 0, ")"));
                cuts.Add((Prev(m, s - 1) + 1, s + x.Length));
            }

            if (mem.Body < 0) Convert(from, to, w.Canon(mem.Type, t));
            else
            {
                var ret = w.Canon(mem.Type, t);
                if (IsTarget(ret) && !text.Contains("=>"))
                    foreach (Match r in ReturnRx.Matches(text))
                    {
                        var a = from + r.Index + r.Length;
                        Convert(a, ExprEnd(a), ret);
                    }

                foreach (Match x in LoopRx.Matches(text))
                {
                    var target = w.Canon(x.Groups["type"].Value, t);
                    if (!IsColl(target)) continue;
                    var open = m.IndexOf('(', from + x.Index);
                    var close = SourceScanner.FindClose(m, open);
                    if (close > 0) Convert(from + x.Index + x.Length, close, "List<" + target + ">");
                }

                foreach (Match x in AssignRx.Matches(text))
                {
                    var s = from + x.Index;
                    var b = Prev(m, s - 1);
                    if (At(m, b) is '.' or ']' or ')' or '+' or '-' or '*' or '/' or '!') continue;
                    if (b == s - 1 && At(m, b) is '<' or '>') continue;
                    if (At(m, b) is '{' or ',' && InInitializer(s)) continue;
                    var a = s + x.Length;
                    Convert(a, ExprEnd(a), Infer(s, s + x.Groups["lhs"].Length));
                }
            }

            foreach (Match x in CallRx.Matches(text))
            {
                var name = x.Groups["name"].Value;
                if (NotCalls.Contains(name)) continue;
                var coll = name is "add" or "set" or "put" or "addAll";
                var chain = name is "base" or "this" && from + x.Index < mem.Body;
                var narrowOnly = !coll && !chain && !w.CallNames.Contains(name);
                if (narrowOnly && !w.RecordCallNames.Contains(name)) continue;
                var s = from + x.Index;
                var open = s + x.Length - 1;
                var close = SourceScanner.FindClose(m, open);
                if (narrowOnly && (close < 0 || m.IndexOf("__r", open, close - open, StringComparison.Ordinal) < 0)) continue;
                if (close < 0 || string.IsNullOrWhiteSpace(m.Substring(open + 1, close - open - 1))) continue;
                var args = Split(m, open + 1, close);
                var b = Prev(m, s - 1);
                string recv = null;
                var qualified = At(m, b) == '.';
                if (qualified)
                {
                    if (At(m, b - 1) == '?') continue;
                    var r = OperandStart(b);
                    var nestedNew = !coll && IsNewQualified(s);
                    if (r < 0 && !nestedNew) continue;
                    recv = r < 0 ? null : Infer(r, b);
                    if (recv == null && !nestedNew) continue;
                    if (name == "addAll" && args.Count == 1 && (IsSeq(recv, "List") || IsSeq(recv, "Set")))
                    {
                        Convert(args[0].Start, args[0].End, "List<" + Args(recv)[0] + ">");
                        continue;
                    }

                    if (IsColl(recv))
                    {
                        var ga = Args(recv);
                        if (Head(recv) == "List" && name == "add" && args.Count == 1) Convert(args[0].Start, args[0].End, ga[0]);
                        else if (Head(recv) == "List" && name is "add" or "set" && args.Count == 2) Convert(args[1].Start, args[1].End, ga[0]);
                        else if (Head(recv) == "Map" && name == "put" && args.Count == 2) Convert(args[1].Start, args[1].End, ga[1]);
                        continue;
                    }
                }

                if (!chain && !narrowOnly && !w.CallNames.Contains(name)) continue;
                List<Member> cands;
                if (chain) cands = (name == "base" ? w.Base(t) : t)?.Members.Where(c => c.IsCtor).ToList() ?? new();
                else if (WordBefore(m, s) == "new" || (qualified && IsNewQualified(s)))
                {
                    cands = w.ByName[name].Where(c => c.IsCtor).ToList();
                    if (qualified)
                    {
                        var outerName = WordBefore(m, b);
                        var scoped = cands.Where(c => c.Owner.Outer?.Name == outerName).ToList();
                        if (scoped.Count > 0) cands = scoped;
                    }
                }
                else if (qualified) cands = w.Types.TryGetValue(recv, out var d) ? w.Lookup(d, name, true) : new();
                else cands = LookupHere(name, true);
                cands = cands.Where(c => c.Params.Count == args.Count).ToList();
                if (cands.Count == 0) continue;
                for (var i = 0; i < args.Count; i++)
                {
                    var targets = cands.Select(c => w.Canon(c.Params[i].Type, c.Owner)).ToList();
                    if (!targets.Any(IsTarget))
                    {
                        if (targets.Distinct().Count() == 1) Narrow(args[i].Start, args[i].End, targets[0]);
                        continue;
                    }
                    var src = Infer(args[i].Start, args[i].End);
                    if (src != null && AsyncCompatSupport.IteratorInterfaces is { Count: > 0 } ifs && w.Types.TryGetValue(src, out var sd) && sd.Kind == "interface" && ifs.ContainsKey(sd.Name) && !targets.Contains(src) && !targets.Contains("object") && targets.FirstOrDefault(x => IsSeq(x, "Iterator")) is { } it)
                    {
                        Convert(args[i].Start, args[i].End, it);
                        continue;
                    }

                    if (!IsSource(src)) continue;
                    if (targets.Contains(src)) continue;
                    var exactIterable = "Iterable<" + Args(src)[0] + ">";
                    if (Head(src) is "List" or "Set" && targets.Contains(exactIterable))
                    {
                        // The implicit List<SObject> conversion would otherwise compete with Iterable<T>.
                        if (targets.Contains("List<SObject>"))
                        {
                            var (s0, e0) = (Next(m, args[i].Start), Prev(m, args[i].End - 1) + 1);
                            wraps.Add((s0, e0, "((" + Spell(exactIterable) + ")(", 0, "))"));
                        }

                        continue;
                    }

                    if (IsSeq(src, "Iterator"))
                    {
                        if (targets.Contains("object")) continue;
                        var up = targets.Where(x => w.CanUp(src, x)).Distinct().ToList();
                        if (up.Count == 1) Convert(args[i].Start, args[i].End, up[0]);
                        continue;
                    }

                    // A collection overload is more specific than an Object one.
                    if (targets.Any(x => !IsTarget(x) && x != "object" && MayAccept(x))) continue;
                    var fit = targets.Where(x => w.CanUp(src, x)).Distinct().ToList();
                    if (fit.Count > 1 && targets.Contains("object"))
                    {
                        var specific = fit.Where(x => Args(x)[^1] != "object").ToList();
                        if (specific.Count == 1) fit = specific;
                    }
                    if (fit.Count == 1) Convert(args[i].Start, args[i].End, fit[0]);
                    else if (fit.Count == 0 && src == "List<SObject>")
                    {
                        var down = cands.Where(c => c.Params.Select((p, k) => (T: w.Canon(p.Type, c.Owner), K: k)).All(p => p.K == i || p.T == null || !IsColl(p.T) || Infer(args[p.K].Start, args[p.K].End) is not { } o || !IsColl(o) || o == p.T || w.CanUp(o, p.T)))
                            .Select(c => w.Canon(c.Params[i].Type, c.Owner)).Where(x => IsSeq(x, "List") && (w.IsRecord(Args(x)[0]) || Args(x)[0] == "AggregateResult")).Distinct().ToList();
                        if (down.Count == 1)
                        {
                            var (s0, e0) = (Next(m, args[i].Start), Prev(m, args[i].End - 1) + 1);
                            wraps.Add((s0, e0, "((" + Spell(down[0]) + ")(", 0, "))"));
                        }
                    }
                }
            }

            if (text.Contains("ApiName", StringComparison.Ordinal))
                foreach (Match x in Regex.Matches(text, @"(?<=\.)ApiName\b(?!\s*(?:\(|=[^=]))"))
                {
                    var at = from + x.Index;
                    if (At(m, at - 2) == '?') continue;
                    var r = OperandStart(at - 1);
                    if (r >= 0 && Infer(r, at - 1) is { } owner && ApiNameOwners.Contains(owner) && !w.Types.ContainsKey(owner))
                        wraps.Add((at, at + 7, "MxApiName", 7, ""));
                }

            Emit();
        }

        private readonly List<(int, int)> cuts = new();

        // Whether an overload with this non-collection parameter could take a collection argument.
        private bool MayAccept(string x)
        {
            if (x == null || x == "object") return true;
            if (x.Contains('<')) return !IsSeq(x, "Set");
            if (w.Types.TryGetValue(x, out var d)) return d.Kind == "interface" && w.Supers(d).Any(s => s.Contains('<'));
            return Runtime.Value.Interfaces.Contains(x) || x is "IEnumerable" or "IList" or "dynamic" or "ICollection" or "IDictionary";
        }

        private bool IsNewQualified(int s)
        {
            var i = s;
            while (i > from && (Id(m[i - 1]) || m[i - 1] == '.')) i--;
            return WordBefore(m, i) == "new";
        }

        private bool InInitializer(int at)
        {
            var depth = 0;
            for (var i = at - 1; i >= from; i--)
            {
                if (m[i] == '}') depth++;
                else if (m[i] == '{')
                {
                    if (depth-- > 0) continue;
                    var k = Math.Max(from, i - 200);
                    return Regex.IsMatch(m.Substring(k, i - k), @"\bnew\s+[\w.<>,\s]+(?:\(\s*\))?\s*$");
                }
            }

            return false;
        }

        private void Emit()
        {
            if (wraps.Count == 0) return;
            var edits = new List<(int At, int Order, int Len, string Text)>();
            var seen = new HashSet<(int, int)>();
            foreach (var x in wraps)
            {
                if (!seen.Add((x.Start, x.End)))
                {
                    // An upcast around an explicit cast of the same span goes outside it.
                    var k = edits.FindIndex(e => e.At == x.Start && e.Order == -(x.End - x.Start));
                    if (k >= 0 && x.Cut == 0 && x.Close == ")" && x.Open.StartsWith(Cov + "Up", StringComparison.Ordinal) && edits[k].Len > 0 && edits[k].Text.StartsWith(Cov + "Cast<", StringComparison.Ordinal))
                    {
                        var j = edits.FindIndex(e => e.At == x.End && e.Order == int.MinValue + (x.End - x.Start));
                        if (j >= 0)
                        {
                            edits[k] = (x.Start, edits[k].Order, edits[k].Len, x.Open + edits[k].Text);
                            edits[j] = (x.End, edits[j].Order, 0, edits[j].Text + ")");
                        }
                    }
                    continue;
                }
                var span = x.End - x.Start;
                edits.Add((x.Start, -span, x.Cut, x.Open));
                if (x.Close.Length > 0) edits.Add((x.End, int.MinValue + span, 0, x.Close));
            }

            foreach (var (a, b) in cuts) edits.Add((a, 0, b - a, ""));
            var sb = new StringBuilder();
            var pos = from;
            foreach (var e in edits.OrderBy(e => e.At).ThenBy(e => e.Order))
            {
                if (e.At < pos) return;
                sb.Append(code, pos, e.At - pos).Append(e.Text);
                pos = e.At + e.Len;
            }

            sb.Append(code, pos, to - pos);
            f.Edits.Add((from, to - from, sb.ToString()));
        }

        private void Convert(int a, int b, string target)
        {
            if (!IsTarget(target))
            {
                Narrow(a, b, target);
                return;
            }

            a = Next(m, a);
            b = Prev(m, b - 1) + 1;
            if (b <= a) return;

            var q = TopLevel(a, b, '?');
            if (q >= 0 && At(m, q + 1) != '?')
            {
                var c = TopLevel(q + 1, b, ':');
                if (c < 0) return;
                Convert(q + 1, c, target);
                Convert(c + 1, b, target);
                return;
            }

            if (q >= 0)
            {
                Convert(a, q, target);
                Convert(q + 2, b, target);
                return;
            }

            var src = Infer(a, b);
            if (src == null && target == "List<ID>" && m[b - 1] == ')')
            {
                var o = FindOpen(m, b - 1);
                if (o > a && Regex.IsMatch(m.Substring(a, o - a), @"^[\w.\s\[\]()]+\.\s*(?:apexSplit|split)\s*$")) src = "List<string>";
            }

            if (src != null && IsSeq(target, "Iterator") && AsyncCompatSupport.IteratorInterfaces is { Count: > 0 } ifaces && w.Types.TryGetValue(src, out var sd) && sd.Kind == "interface" && ifaces.ContainsKey(sd.Name))
            {
                wraps.Add((a, b, Cov + "UpIterator<" + Spell(Args(target)[0]) + ">(", 0, ")"));
                return;
            }

            if (IsSeq(src, "Map") && IsSeq(target, "Map") && src != target)
            {
                var (from, want) = (Args(src), Args(target));
                if (from.Count == 2 && want.Count == 2 && from[0] == want[0] && from[1] == "List<SObject>" && IsSeq(want[1], "List") && w.IsRecord(Args(want[1])[0]))
                {
                    wraps.Add((a, b, Cov + "Cast<" + Spell(target) + ">(", 0, ")"));
                    return;
                }
            }

            if (src == target || !w.CanUp(src, target)) return;
            if (IsSeq(target, "Iterator")) wraps.Add((a, b, Cov + "UpIterator<" + Spell(Args(target)[0]) + ">(", 0, ")"));
            else if (IsSeq(target, "Iterable")) wraps.Add((a, b, Cov + "UpIterable<" + Spell(Args(target)[0]) + ">(", 0, ")"));
            else wraps.Add((a, b, Cov + "Up<" + Spell(target) + ">(", 0, ")"));
        }

        // Custom parent relationships are exposed as SObject.
        private void Narrow(int a, int b, string target)
        {
            if (target == null || !w.IsRecord(target)) return;
            a = Next(m, a);
            b = Prev(m, b - 1) + 1;
            if (b <= a) return;
            var text = m.Substring(a, b - a);
            if (!Regex.IsMatch(text, @"^(?:this\s*\.\s*)?@?\w+(?:\s*\.\s*@?\w+)*\s*\.\s*\w+__r$")) return;
            var owner = Infer(a, a + text.LastIndexOf('.'));
            if (owner == null || !owner.Contains("__") || !w.IsRecord(owner)) return;
            wraps.Add((a, b, "((" + target + ")(", 0, "))"));
        }

        private int TopLevel(int a, int b, char want)
        {
            for (var i = a; i < b; i++)
            {
                var c = m[i];
                if (c is '(' or '[' or '{') { var e = SourceScanner.FindClose(m, i); if (e < 0) return -1; i = e; continue; }
                if (c == '<') { var e = GenericSpan.End(m, i); if (e > i) { i = e; continue; } }
                if (c != want) continue;
                if (c == '?' && At(m, i + 1) is '.' or '[') continue;
                if (c == ':' && (At(m, i + 1) == ':' || At(m, i - 1) == ':')) continue;
                return i;
            }

            return -1;
        }

        private int ExprEnd(int a)
        {
            for (var i = a; i < to; i++)
            {
                var c = m[i];
                if (c is '(' or '[' or '{') { var e = SourceScanner.FindClose(m, i); if (e < 0) return i; i = e; continue; }
                if (c == '<') { var e = GenericSpan.End(m, i); if (e > i) { i = e; continue; } }
                if (c is ';' or ',' or ')' or ']' or '}') return i;
            }

            return to;
        }

        private int OperandEnd(int a)
        {
            var i = a;
            if (At(m, i) == '(')
            {
                var c = SourceScanner.FindClose(m, i);
                if (c < 0) return a;
                var inner = m.Substring(i + 1, c - i - 1).Trim();
                i = c + 1;
                var n = Next(m, i);
                if ((Id(At(m, n)) || At(m, n) == '(') && Regex.IsMatch(inner, @"^[\w.<>,\s:]+$")) return OperandEnd(n);
            }
            else
            {
                if (!Id(At(m, i)) && At(m, i) != '@') return a;
                if (WordAt(m, i) == "new")
                {
                    i = Next(m, i + 3);
                    while (Id(At(m, i)) || At(m, i) == '.') i++;
                    if (At(m, i) == '<') { var g = GenericClose(m, i); if (g < 0) return a; i = g + 1; }
                    var n = Next(m, i);
                    if (At(m, n) == '(') { i = SourceScanner.FindClose(m, n) + 1; n = Next(m, i); }
                    if (At(m, n) == '{') i = SourceScanner.FindClose(m, n) + 1;
                    if (i <= 0) return a;
                }
                else
                {
                    while (Id(At(m, i)) || At(m, i) == '@' || (At(m, i) == ':' && At(m, i + 1) == ':')) i += At(m, i) == ':' ? 2 : 1;
                }
            }

            while (true)
            {
                var c = At(m, i);
                if (char.IsWhiteSpace(c))
                {
                    var n = Next(m, i);
                    if (At(m, n) != '.') return i;
                    i = n;
                    c = '.';
                }

                if (c is '(' or '[') { var e = SourceScanner.FindClose(m, i); if (e < 0) return i; i = e + 1; continue; }
                if (c == '<') { var g = GenericSpan.End(m, i); if (g > i && At(m, g + 1) == '(') { i = g + 1; continue; } return i; }
                if (c == '.' && (Id(At(m, Next(m, i + 1))) || At(m, i + 1) == '@'))
                {
                    i = Next(m, i + 1);
                    while (Id(At(m, i)) || At(m, i) == '@') i++;
                    continue;
                }

                return i;
            }
        }

        private int OperandStart(int end)
        {
            var i = Prev(m, end - 1);
            var start = -1;
            while (i >= from)
            {
                var c = m[i];
                if (c is ')' or ']')
                {
                    var o = FindOpen(m, i);
                    if (o < from) return -1;
                    start = o;
                    var p = Prev(m, o - 1);
                    if (At(m, p) == '>' ) { var g = GenericOpen(m, p); if (g < 0) return -1; i = g - 1; continue; }
                    if (At(m, p) is ')' or ']') { i = p; continue; }
                    if (Id(At(m, p)) && WordBefore(m, o) is not ("return" or "in" or "else" or "case" or "is" or "if" or "while")) { i = p; continue; }
                    return start;
                }

                if (!Id(c)) return -1;
                while (i >= from && Id(m[i])) i--;
                if (At(m, i) == '@') i--;
                start = i + 1;
                if (WordBefore(m, start) == "new") return At(m, Next(m, start + WordAt(m, start).Length)) == '(' ? Prev(m, start - 1) - 2 : -1;
                if (At(m, i) == ':' && At(m, i - 1) == ':') { i -= 2; continue; }
                var q = Prev(m, i);
                if (At(m, q) != '.') return start;
                if (At(m, q - 1) == '?') return -1;
                i = Prev(m, q - 1);
            }

            return -1;
        }

        private List<Member> LookupHere(string name, bool method)
        {
            for (var s = t; s != null; s = s.Outer)
            {
                var hits = w.Lookup(s, name, method);
                if (hits.Count > 0) return hits;
            }

            return new();
        }

        private string Var(string name, int at)
        {
            string best = null;
            var pos = int.MinValue;
            foreach (var l in locals)
                if (l.Name == name && l.At <= at && l.At >= pos) { best = l.Type; pos = l.At; }
            if (best != null) return best;
            var hit = LookupHere(name, false).FirstOrDefault();
            return hit == null ? null : w.Canon(hit.Type, hit.Owner);
        }

        private static string Single(World w, IEnumerable<Member> cands, int argc)
        {
            var types = cands.Where(c => c.Params.Count == argc).Select(c => w.Canon(c.Type, c.Owner)).Distinct().ToList();
            return types.Count == 1 ? types[0] : null;
        }

        private string Overload(IEnumerable<Member> cands, int open, int close)
        {
            var list = cands.ToList();
            var argc = Argc(open, close);
            var single = Single(w, list, argc);
            if (single != null || argc == 0) return single;
            var same = list.Where(c => c.Params.Count == argc).ToList();
            var args = Split(m, open + 1, close);
            for (var i = 0; i < argc && same.Count > 1; i++)
            {
                var k = i;
                if (same.Select(c => w.Canon(c.Params[k].Type, c.Owner)).Distinct().Count() < 2) continue;
                var text = code.Substring(args[k].Start, args[k].End - args[k].Start).Trim();
                var type = text.StartsWith('"') ? "string" : Infer(args[k].Start, args[k].End);
                if (type == null && Regex.IsMatch(text, @"^SchemaCatalog\.GetType\(.*\.fields\.getMap\(\)\.get\(""\w+""\)$")) type = "SObjectField";
                if (type == null) continue;
                var exact = same.Where(c => w.Canon(c.Params[k].Type, c.Owner) == type).ToList();
                if (exact.Count > 0) same = exact;
                else if (w.Types.ContainsKey(type))
                {
                    var fits = same.Where(c => w.Canon(c.Params[k].Type, c.Owner) is var want && (!w.Types.ContainsKey(want ?? "") || w.Widens(type, want))).ToList();
                    if (fits.Count > 0) same = fits;
                }
            }

            return Single(w, same, argc);
        }

        private string Infer(int a, int b)
        {
            a = Next(m, a);
            b = Prev(m, b - 1) + 1;
            if (b <= a) return null;
            string cur;
            var i = a;
            if (m[i] == '\u0001')
            {
                while (i < b && m[i] == '\u0001') i++;
                cur = "string";
            }
            else if (m[i] == '(')
            {
                var c = SourceScanner.FindClose(m, i);
                if (c < 0 || c >= b) return null;
                var inner = m.Substring(i + 1, c - i - 1).Trim();
                var n = Next(m, c + 1);
                if (n < b && (Id(m[n]) || m[n] == '(') && Regex.IsMatch(inner, @"^[\w.<>,\s:]+$"))
                    return OperandEnd(n) == b ? w.Canon(inner, t) : null;
                cur = Infer(i + 1, c);
                i = c + 1;
            }
            else
            {
                var word = Word(ref i);
                if (word.Length == 0) return null;
                if (word == "new")
                {
                    i = Next(m, i);
                    var s = i;
                    while (Id(At(m, i)) || At(m, i) == '.') i++;
                    if (At(m, i) == '<') { var g = GenericClose(m, i); if (g < 0) return null; i = g + 1; }
                    cur = w.Canon(m.Substring(s, i - s), t);
                    var n = Next(m, i);
                    if (n < b && m[n] == '(') { i = SourceScanner.FindClose(m, n) + 1; n = Next(m, i); }
                    if (n < b && m[n] == '{') i = SourceScanner.FindClose(m, n) + 1;
                    if (i <= 0) return null;
                }
                else if (word == "this") cur = t.Qualified;
                else if (word == "base") cur = w.Base(t)?.Qualified;
                else if (At(m, i) == '(')
                {
                    var c = SourceScanner.FindClose(m, i);
                    if (c < 0) return null;
                    cur = Overload(LookupHere(word, true), i, c);
                    i = c + 1;
                }
                else if (word == "Soql" && At(m, i) == '.')
                {
                    i++;
                    var fn = Word(ref i);
                    string g = null;
                    if (At(m, i) == '<') { var e = GenericClose(m, i); if (e < 0) return null; g = m.Substring(i + 1, e - i - 1); i = e + 1; }
                    if (At(m, i) != '(') return null;
                    var c = SourceScanner.FindClose(m, i);
                    if (c < 0) return null;
                    cur = fn switch
                    {
                        "query" when g != null => "List<" + w.Canon(g, t) + ">",
                        "queryOne" or "queryOneOrNull" when g != null => w.Canon(g, t),
                        "strict" => Infer(i + 1, c),
                        "dynamicQuery" => "List<SObject>",
                        _ => null
                    };
                    i = c + 1;
                }
                else
                {
                    cur = Var(word, a);
                    if (cur == null) cur = w.Find(word, t)?.Qualified;
                }
            }

            while (cur != null && i < b)
            {
                i = Next(m, i);
                if (i >= b) break;
                if (m[i] == '[')
                {
                    var c = SourceScanner.FindClose(m, i);
                    if (c < 0 || Head(cur) != "List" || !IsColl(cur)) return null;
                    cur = Args(cur)[0];
                    i = c + 1;
                    continue;
                }

                if (m[i] != '.') return null;
                i = Next(m, i + 1);
                var name = Word(ref i);
                if (name.Length == 0) return null;
                var call = At(m, i) == '(';
                int open = i, shut = i;
                if (call)
                {
                    var c = SourceScanner.FindClose(m, i);
                    if (c < 0) return null;
                    shut = c;
                    i = c + 1;
                }

                if (w.Types.TryGetValue(cur, out var d))
                {
                    if (call) cur = Overload(w.Lookup(d, name, true), open, shut);
                    else
                    {
                        var hit = w.Lookup(d, name, false).FirstOrDefault();
                        cur = hit != null ? w.Canon(hit.Type, hit.Owner) : w.Types.ContainsKey(cur + "." + name) ? cur + "." + name : null;
                    }

                    continue;
                }

                if (cur == "EventBus.ChangeEventHeader" && HeaderLists.Contains(name)) { cur = "List<string>"; continue; }
                if (!call) return null;
                if (cur == "string" && name is "apexSplit" or "split") { cur = "List<string>"; continue; }
                var head = Head(cur);
                var ga = cur.Contains('<') && cur.EndsWith(">") ? Args(cur) : null;
                if (ga == null) return null;
                cur = (head, name) switch
                {
                    ("List", "get" or "remove" or "set") => ga[0],
                    ("List", "clone" or "deepClone") => cur,
                    ("Map", "get" or "remove" or "put") => ga[^1],
                    ("Map", "values") => "List<" + ga[^1] + ">",
                    ("Map", "keySet") => "Set<" + ga[0] + ">",
                    ("Map", "clone" or "deepClone") => cur,
                    ("Set", "clone") => cur,
                    ("List" or "Set" or "Iterable", "iterator") => "Iterator<" + ga[0] + ">",
                    ("Iterator", "next") => ga[0],
                    _ => null
                };
            }

            return cur;
        }

        private int Argc(int open, int close) =>
            string.IsNullOrWhiteSpace(m.Substring(open + 1, close - open - 1)) ? 0 : Split(m, open + 1, close).Count;

        private string Word(ref int i)
        {
            var s = i;
            if (At(m, i) == '@') i++;
            while (Id(At(m, i))) i++;
            return m.Substring(s, i - s);
        }
    }
}
