using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Resolver extensions: sharing reasons, bare Schema types and relational comparison of strings.
internal static partial class NameResolutionSupport
{
    private static readonly HashSet<string> StringExtensions = Words(
        "abbreviate capitalize center deleteWhitespace difference escapeCsv escapeHtml4 escapeXml left leftPad mid normalizeSpace remove removeEnd removeStart repeat replace replaceAll replaceFirst replaceOnce reverse right rightPad substring substringAfter substringAfterLast substringBefore substringBeforeLast substringBetween swapCase toLowerCase toUpperCase trim uncapitalize");

    private static readonly HashSet<string> AnyStringExtensions = Words("toString format formatGmt toPlainString");

    private static readonly HashSet<string> OrderedMethods = Words("toLowerCase toUpperCase trim substring left right toString replace substringBefore substringAfter");

    private static readonly Dictionary<string, string> CompareNames = new() { ["<"] = "Lt", ["<="] = "Le", [">"] = "Gt", [">="] = "Ge" };

    internal static void ExtendRuntime()
    {
        var rt = Runtime.Value;
        if (rt.Top.ContainsKey("Search")) return;
        var search = new TypeSym { Name = "Search", Open = true };
        search.Add(true, "query", "List<List<SObject>>", true);
        rt.Top["Search"] = search;
    }

    // Catalog objects generated for this project, and catalog fields added to built-in ones.
    private static void AddCatalogTypes(World w)
    {
        foreach (var o in CatalogSchemaSupport.All)
        {
            TypeSym t;
            if (o.Builtin)
            {
                if (o.Members.Count == 0 || !w.Top.TryGetValue(o.Clr, out var shared)) continue;
                t = new TypeSym { Name = shared.Name, Emit = shared.Emit, Kind = shared.Kind, IsSObject = shared.IsSObject, Open = shared.Open };
                t.Bases.AddRange(shared.Bases);
                foreach (var kv in shared.Fields) t.Fields[kv.Key] = kv.Value;
                foreach (var kv in shared.Methods) t.Methods[kv.Key] = kv.Value;
                foreach (var kv in shared.Nested) t.Nested[kv.Key] = kv.Value;
            }
            else
            {
                if (w.Top.ContainsKey(o.Clr)) continue;
                t = new TypeSym { Name = o.Clr, IsSObject = true };
                t.Bases.Add("SObject");
                var sot = t.Add(false, "SObjectType", "SObjectType", true);
                if (o.Entry?.Find("SobjectType") != null) sot.Exact.Add("SobjectType");
                t.Add(true, "getSObjectType", "SObjectType", true);
            }
            foreach (var m in o.Members.Values)
                if (!t.Fields.ContainsKey(m.Name)) t.Add(false, m.Name, MapType(m.Clr), false);
            w.Top[o.Clr] = t;
        }
    }

    internal static void ExtendProject(IEnumerable<CustomObject> custom, IEnumerable<string> scripts)
    {
        var w = project;
        if (w == null) return;
        foreach (var c in custom)
        {
            if (!w.Top.TryGetValue(c.Name, out var t)) continue;
            foreach (var f in c.Fields)
                if (f.Name != null && t.Fields.TryGetValue(f.Name, out var s) && s.Type == null) s.Type = CustomObjectSupport.ApexType(f);
        }

        var dw = new TypeSym { Name = "DataWeaveScriptResource", Open = true };
        foreach (var n in scripts)
        {
            var child = new TypeSym { Name = n, Outer = dw };
            child.Bases.Add("DataWeave.Script");
            dw.Nested[n] = child;
        }

        w.Top.TryAdd(dw.Name, dw);
    }

    private sealed partial class Resolver
    {
        // C# does not look inside a class for names used in its own base list.
        private void QualifyHeaderTypes(Decl d)
        {
            if (d.Inner.Count == 0) return;
            var open = Index(d.Open);
            for (var k = Index(d.NameAt) + 1; k < open; k++)
            {
                if (!Id(k) || T(k - 1) == "." || T(k - 1) is not ("<" or ",")) continue;
                if (d.Sym.Nested.TryGetValue(T(k), out var n) && (d.Outer == null || w.Lookup(T(k), d.Outer.Sym) != n))
                    edits[t[k].At] = (t[k].Len, d.Sym.Out + "." + n.Out);
            }
        }

        // List<SObject> converts implicitly from other lists, so it ties with an Iterable<T> overload.
        private void PickIterableOverload(int open, TypeSym owner, string method)
        {
            if (owner == null || !owner.User || !owner.Methods.TryGetValue(method, out var sym) || sym.Overloads == null) return;
            var close = t[open].Match;
            if (close < 0 || !Id(open + 1) || close != open + 2) return;
            var target = sym.Overloads.FirstOrDefault(o => o.StartsWith("Iterable<", StringComparison.OrdinalIgnoreCase) || o.StartsWith("System.Iterable<", StringComparison.OrdinalIgnoreCase));
            if (target == null || !sym.Overloads.Any(o => Regex.IsMatch(o, @"^List<\s*SObject\s*>$", RegexOptions.IgnoreCase))) return;
            var local = FindLocal(T(open + 1), open + 1);
            var type = local?.Type ?? w.Member(self, T(open + 1), false)?.Type;
            if (type == null || !Regex.IsMatch(type, @"^(List|Set)<", RegexOptions.IgnoreCase)) return;
            var have = Args(type);
            var want = Args(target);
            if (have.Count != 1 || want.Count != 1 || !Eq(have[0], want[0])) return;
            Prefix(t[open + 1].At, "(Iterable<" + want[0] + ">)");
        }

        // Apex accepts Schema types such as PicklistEntry without their qualifier.
        private TypeSym BareSchemaType(string name)
        {
            if (!w.SchemaClass.Nested.TryGetValue(name, out var t)) return null;
            return t;
        }

        // Schema.Foo__Share.RowCause.Reason__c is a string constant.
        private int RowCause(int i, TypeSym type)
        {
            if (!Is(i + 2, "RowCause") || T(i + 3) != "." || !Id(i + 4) || T(i + 5) == "(") return -1;
            if (!type.Name.EndsWith("Share", StringComparison.OrdinalIgnoreCase)) return -1;
            var value = CustomObjectSupport.RowCause(type.Name, T(i + 4));
            edits.Remove(t[i].At);
            Put(t[i].At, t[i + 4].At + t[i + 4].Len, "'" + value + "'");
            vals[i + 4] = Of("String");
            return i + 5;
        }

        private void Prefix(int at, string text)
        {
            if (edits.TryGetValue(at, out var e)) edits[at] = (e.Len, text + e.Text);
            else edits[at] = (0, text);
        }

        private void Suffix(int at, string text)
        {
            if (edits.TryGetValue(at, out var e)) edits[at] = (e.Len, e.Text + text);
            else edits[at] = (0, text);
        }

        private bool IsLiteral(int i) => T(i).StartsWith('\u0001');

        private static bool Stop(string s) => s is "" or ";" or "," or "?" or ":" or "&&" or "||" or "??" or "=" or "+=" or "-=" or "*=" or "/="
            or "==" or "!=" or "===" or "!==" or "=>" or "<" or ">" or "<=" or ">=" or "{" or "}" or "&" or "|" or "^";

        private int OperandStart(int op, int floor)
        {
            var k = op - 1;
            while (k >= floor)
            {
                var s = T(k);
                if (s is ")" or "]")
                {
                    if (t[k].Match < floor) return -1;
                    // A control header ends before the operand: if (x) a < b ...
                    if (s == ")" && (Is(t[k].Match - 1, "if") || Is(t[k].Match - 1, "while") || Is(t[k].Match - 1, "for") || Is(t[k].Match - 1, "catch"))) break;
                    k = t[k].Match - 1;
                    continue;
                }

                if (s is "(" or "[" || Stop(s)) break;
                if (Id(k) && (Is(k, "return") || Is(k, "else") || Is(k, "do") || Is(k, "throw"))) break;
                if (Is(k, "instanceof")) return -1;
                k--;
            }

            return k + 1;
        }

        private int OperandEnd(int op, int limit)
        {
            var k = op + 1;
            while (k < limit)
            {
                var s = T(k);
                if (s is "(" or "[")
                {
                    if (t[k].Match < 0 || t[k].Match >= limit) return -1;
                    k = t[k].Match + 1;
                    continue;
                }

                if (s is ")" or "]" || Stop(s)) break;
                if (Is(k, "instanceof")) return -1;
                k++;
            }

            return k - 1;
        }

        // "String", "ID", "other" or null when unknown.
        private string Kind(int from, int to)
        {
            if (from > to) return null;
            var additive = false;
            string kind = null;
            var start = from;
            for (var k = from; k <= to + 1; k++)
            {
                if (k <= to && t[k].Match > k) { k = t[k].Match; continue; }
                if (k <= to && T(k) is not ("+" or "-" or "*" or "/")) continue;
                if (k == start && k <= to) { start = k + 1; kind = "other"; continue; }
                var part = TermKind(start, k - 1);
                if (k > to && !additive) return kind ?? part;
                additive = true;
                kind = kind == "String" || part == "String" ? "String" : kind == "other" || part == "other" ? "other" : null;
                start = k + 1;
            }

            return kind;
        }

        private static string KindOf(Val v)
        {
            if (v.IsType || string.IsNullOrEmpty(v.Text)) return null;
            var name = v.Text.StartsWith("System.", StringComparison.OrdinalIgnoreCase) ? v.Text.Substring(7) : v.Text;
            if (Eq(name, "String")) return "String";
            if (Eq(name, "Id")) return "ID";
            if (Eq(name, "Object")) return null;
            return "other";
        }

        private string TermKind(int from, int to)
        {
            if (from > to) return null;
            if (IsLiteral(from) && from == to) return "String";
            if (char.IsDigit(T(from)[0])) return "other";
            if (Is(from, "null")) return null;
            if (T(from) == "(" && t[from].Match > from)
            {
                var close = t[from].Match;
                if (casts.Contains(close + 1)) return vals.TryGetValue(from, out var c) ? KindOf(c) : null;
                if (close == to) return Kind(from + 1, to - 1);
            }

            if (vals.TryGetValue(to, out var v))
            {
                var known = KindOf(v);
                if (known != null) return known;
            }

            if (T(to) == ")" && t[to].Match > from && Dot(t[to].Match - 2))
            {
                var name = T(t[to].Match - 1);
                if (AnyStringExtensions.Contains(name)) return "String";
                vals.TryGetValue(t[to].Match - 3, out var recv);
                if (Eq(name, "name") && recv.Type is { IsEnum: true }) return "String";
                if (StringExtensions.Contains(name) && (recv.Type == null || recv.Type.Name == "String")) return "String";
            }

            return null;
        }

        // Operands that RewriteStringOrder already recognizes in the generated C#.
        private bool OrderedLater(int from, int to)
        {
            if (from > to || TermKind(from, to) != "String") return false;
            if (IsLiteral(from)) return true;
            if (T(from) == "(" && casts.Contains(t[from].Match + 1)) return true;
            if (from == to) return Id(from);
            if (to == from + 2 && Id(from) && T(from + 1) == "." && Id(to))
            {
                if (Is(from, "this") || Is(from, "super")) return true;
                return vals.TryGetValue(from, out var recv) && recv.Type is { User: true };
            }

            if (T(to) != ")" || !Dot(t[to].Match - 2)) return false;
            var name = T(t[to].Match - 1);
            for (var k = t[to].Match + 1; k < to; k++) if (T(k) is "(" or ")") return false;
            for (var k = from; k < t[to].Match; k++) if (!Id(k) && T(k) != "." && !IsLiteral(k)) return false;
            return OrderedMethods.Contains(name) || from == t[to].Match - 3 && Is(from, "String") && name is "valueOf" or "join" or "format";
        }

        // Supplements RewriteStringOrder with operands only the resolver can type, such as method results and SObject fields.
        private void RewriteComparisons(int from, int to)
        {
            for (var i = from; i < to; i++)
            {
                if (T(i) == "[" && t[i].Match > i && (Is(i + 1, "select") || Is(i + 1, "find"))) { i = t[i].Match; continue; }
                if (!CompareNames.TryGetValue(T(i), out var fn)) continue;
                var a = OperandStart(i, from);
                var b = OperandEnd(i, to);
                if (a < 0 || b < 0 || a >= i || b <= i) continue;
                var left = Kind(a, i - 1);
                var right = Kind(i + 1, b);
                if (left == "other" || right == "other" || left == null && right == null) continue;
                // Leave generic argument lists such as new List<A>().
                if (T(i) is "<" or ">")
                {
                    var h = i - 1;
                    while (Id(h) && T(h - 1) == ".") h -= 2;
                    if (T(i) == "<" && (Is(h - 1, "new") || vals.TryGetValue(i - 1, out var g) && g.IsType)) continue;
                    if (T(i) == ">")
                    {
                        var gs = i;
                        while (gs > 0 && gs > i - 80 && (Id(gs) || T(gs) is "." or "," or ">" or "<"))
                        {
                            if (T(gs) == "<" && GenericEnd(gs) == i)
                            {
                                var k = gs - 1;
                                while (Id(k) && T(k - 1) == ".") k -= 2;
                                if (Is(k - 1, "new") || Is(k - 1, "instanceof") || vals.TryGetValue(gs - 1, out var gt) && gt.IsType) gs = -2;
                                break;
                            }
                            gs--;
                        }
                        if (gs == -2) continue;
                    }
                    if (T(i) == "<" && T(b + 1) is "," or ">" && GenericEnd(i) is var ge and > 0 && (T(ge + 1) is "(" or "{" or "." || Id(ge + 1))) continue;
                }
                var ids = left == "ID" || right == "ID";
                if (!ids && (OrderedLater(a, i - 1) || OrderedLater(i + 1, b))) continue;
                var start = t[a].At;
                var end = t[b].At + t[b].Len;
                var opAt = t[i].At;
                var opEnd = opAt + t[i].Len;
                if (edits.Any(e => e.Key < end && e.Key + e.Value.Len > end || e.Key < start && e.Key + e.Value.Len > start
                    || e.Key < opEnd && e.Key + e.Value.Len > opAt)) continue;
                Prefix(start, (ids ? "ApexIdOrder." : "ApexStringOrder.") + fn + "(");
                edits[opAt] = (t[i].Len, ",");
                Suffix(end, ")");
                i = b;
            }
        }
    }
}
