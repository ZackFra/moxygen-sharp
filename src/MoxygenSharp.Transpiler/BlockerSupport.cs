using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Scope, naming and nullable enum fixes that reuse the project model of the covariance pass.
internal static partial class CovarianceSupport
{
    private static readonly HashSet<string> HeaderLists = new()
    {
        "recordIds", "nulledFields", "diffFields", "changedFields", "getRecordIds", "getNulledFields", "getDiffFields", "getChangedFields"
    };

    private static readonly Regex WordRx = new(@"(?<![\w@])@?[A-Za-z_]\w*");
    private static readonly Regex LoopRx = new(@"\bforeach\s*\(\s*(?<type>[\w.<>,\s\[\]?:]+?)\s+(?<name>@?[A-Za-z_]\w*)\s+in\b");
    private static readonly Regex WriteRx = new(@"(?<![\w@])(?<q>(?:this|base)\s*\.\s*)?(?<name>@?[A-Za-z_]\w*)\s*(?:[-+*/]|\?\?)?=(?![=>])");
    private static readonly Regex RowsCastRx = new(@"\(\s*(?<type>[A-Za-z_]\w*)\s*\)\s*(?=Soql\.dynamicQuery\s*\()");

    private static void FixScopes(World w)
    {
        RenameClashingFields(w);
        QualifyInheritedOuterStatics(w);
        foreach (var t in w.All.Where(t => t.Kind == "class"))
        {
            var f = t.File;
            foreach (var mem in t.Members)
            {
                if (mem.IsCtor && mem.Body >= 0 && w.Base(t) != null) LoosenInheritedFinals(w, t, mem);
                if (mem.Body < 0) continue;
                QualifyShadowedFields(w, t, mem);
                QualifyShadowedCalls(w, t, mem);
                CopyAssignedLoopVariables(f, mem);
            }
        }

        foreach (var f in w.All.Select(t => t.File).Distinct())
        {
            var m = f.Mask;
            if (f.Code.Contains("dynamicQuery"))
                foreach (Match x in RowsCastRx.Matches(m))
                {
                    var type = x.Groups["type"].Value;
                    if (type != "SObject" && !w.IsRecord(type)) continue;
                    var open = m.IndexOf('(', x.Index + x.Length);
                    var close = SourceScanner.FindClose(m, open);
                    if (close < 0 || At(m, Next(m, close + 1)) is '.' or '[' or '?') continue;
                    f.Edits.Add((x.Index, x.Length, $"Soql.single<{type}>("));
                    f.Edits.Add((close + 1, 0, ")"));
                }

        }
    }

    // ---------- fields ----------

    private static Member FieldHere(World w, TypeDecl t, string name)
    {
        var hit = w.Lookup(t, name, false).FirstOrDefault();
        if (hit != null) return hit;
        for (var o = t.Outer; o != null; o = o.Outer)
        {
            hit = w.Lookup(o, name, false).FirstOrDefault();
            if (hit != null) return hit.Has("static") ? hit : null;
        }

        return null;
    }

    private static void LoosenInheritedFinals(World w, TypeDecl t, Member ctor)
    {
        var body = ctor.BodyText;
        foreach (Match x in WriteRx.Matches(body))
        {
            var name = x.Groups["name"].Value;
            if (!x.Groups["q"].Success)
            {
                var b = At(body, Prev(body, x.Index - 1));
                if (b == '.' || Id(b) || b == '>' || ctor.Params.Any(p => p.Name == name)) continue;
            }

            var field = w.Lookup(t, name, false).FirstOrDefault();
            if (field == null || field.Owner == t || !field.Has("readonly")) continue;
            var at = field.ModAt("readonly");
            if (!field.Owner.File.Edits.Any(e => e.Item1 == at)) field.Owner.File.Edits.Add((at, 8, ""));
        }
    }

    // A local or parameter named like a method does not hide calls to that method in Apex.
    private static void QualifyShadowedCalls(World w, TypeDecl t, Member mem)
    {
        var m = t.File.Mask;
        var names = new HashSet<string>(mem.Params.Select(p => p.Name));
        var locals = BodyLocals(m, mem);
        foreach (var l in locals) names.Add(l.Name);
        // `Foo foo = ...; Foo.bar` reads the local, since Apex names ignore case.
        foreach (var (n, type) in mem.Params.Select(p => (p.Name, p.Type)).Concat(locals.Select(l => (l.Name, m.Substring(l.Start, l.At - l.Start).Trim()))))
        {
            if (n == null || type == null || n == type || !n.Equals(type, StringComparison.OrdinalIgnoreCase) || !Regex.IsMatch(type, @"^\w+$")) continue;
            var d = w.Find(type, t);
            if (d == null || d.Kind != "class") continue;
            foreach (Match x in Regex.Matches(mem.BodyText, @"(?<![\w@])" + type + @"\s*\.\s*(?<f>\w+)"))
            {
                var at = mem.Body + x.Index;
                if (At(m, Prev(m, at - 1)) == '.') continue;
                var f = x.Groups["f"];
                var call = At(m, Next(m, mem.Body + f.Index + f.Length)) == '(';
                var hit = w.Lookup(d, f.Value, call).FirstOrDefault();
                if (hit != null && !hit.Has("static")) t.File.Edits.Add((at, type.Length, n));
            }
        }

        foreach (var name in names)
        {
            if (string.IsNullOrEmpty(name) || name.StartsWith('@')) continue;
            var targets = w.Lookup(t, name, true);
            var target = targets.FirstOrDefault();
            if (target == null || target.Owner.Kind != "class" || targets.Any(o => o.Has("static") != target.Has("static"))) continue;
            var isStatic = target.Has("static");
            if (!isStatic && (mem.Has("static") || target.Owner != t && !w.Chain(t).Contains(target.Owner))) continue;
            var owner = isStatic ? target.Owner.Qualified : "this";
            foreach (Match x in Regex.Matches(mem.BodyText, @"(?<![\w@])" + Regex.Escape(name) + @"(?=\s*\()"))
            {
                var at = mem.Body + x.Index;
                var b = At(m, Prev(m, at - 1));
                if (b == '.' || b == '>' || (Id(b) && WordBefore(m, at) is not ("return" or "in" or "else" or "throw"))) continue;
                t.File.Edits.Add((at, 0, owner + "."));
            }
        }
    }

    private static List<(string Name, int Start, int At, char Next)> BodyLocals(string m, Member mem)
    {
        var list = new List<(string, int, int, char)>();
        foreach (Match l in LocalRx.Matches(mem.BodyText))
        {
            var type = l.Groups["type"].Value;
            var name = l.Groups["name"].Value;
            if (NotTypes.Contains(type) || name is "in" or "is" or "as") continue;
            var start = mem.Body + l.Index;
            var at = mem.Body + l.Groups["name"].Index;
            if (At(m, Prev(m, start - 1)) == '.') continue;
            list.Add((name, start, at, At(m, start + l.Length)));
        }

        return list;
    }

    private static int BlockStart(string m, int floor, int at)
    {
        var depth = 0;
        for (var i = at - 1; i > floor; i--)
        {
            if (m[i] == '}') depth++;
            else if (m[i] == '{' && depth-- == 0) return i;
        }

        return floor;
    }

    private static bool IsNamedArg(string m, int floor, int at, int len)
    {
        var a = Next(m, at + len);
        if (At(m, a) != '=' || At(m, a + 1) == '=') return false;
        if (At(m, Prev(m, at - 1)) is not ('{' or ',')) return false;
        var open = BlockStart(m, floor, at);
        var k = Math.Max(0, open - 200);
        return Regex.IsMatch(m.Substring(k, open - k), @"\bnew\s+[\w.<>,\s]+(?:\(\s*\))?\s*$");
    }

    // Before a local is declared, Apex still resolves its name to the field.
    private static void QualifyShadowedFields(World w, TypeDecl t, Member mem)
    {
        var f = t.File;
        var m = f.Mask;
        var locals = BodyLocals(m, mem);
        foreach (var l in locals)
        {
            if (l.Next is not ('=' or ';')) continue;
            var lead = At(m, Prev(m, l.Start - 1));
            if (lead is not ('{' or '}' or ';')) continue;
            var field = FieldHere(w, t, l.Name);
            if (field == null) continue;
            var isStatic = field.Has("static");
            if (!isStatic && (mem.Has("static") || mem.Name == null)) continue;
            var open = BlockStart(m, mem.Body, l.Start);
            if (locals.Any(o => o.Name == l.Name && o.At < l.At && o.At > open)) continue;
            if (mem.Params.Any(p => p.Name == l.Name)) continue;
            var region = m.Substring(open, l.Start - open);
            foreach (Match x in Regex.Matches(region, @"(?<![\w@])" + Regex.Escape(l.Name) + @"(?![\w])"))
            {
                var at = open + x.Index;
                var b = At(m, Prev(m, at - 1));
                var a = At(m, Next(m, at + x.Length));
                if (b is '.' or ':' && (b == '.' || At(m, Prev(m, at - 1) - 1) == ':')) continue;
                if (a is '(' or '<' or '>' || Id(a) && WordAt(m, Next(m, at + x.Length)) is not ("is" or "as" or "in")) continue;
                if (Id(b) && WordBefore(m, at) is not ("return" or "in" or "else" or "case" or "throw")) continue;
                if (IsNamedArg(m, mem.Body, at, x.Length)) continue;
                // Inside a switch label or a type argument list the name is not the field.
                if (b == ',' && a == '>') continue;
                if (mem.IsProperty && l.Name == "value") continue;
                f.Edits.Add((at, 0, (isStatic ? field.Owner.Qualified : "this") + "."));
            }
        }
    }

    private static void CopyAssignedLoopVariables(Src f, Member mem)
    {
        var m = f.Mask;
        var body = mem.BodyText;
        if (!body.Contains("foreach")) return;
        foreach (Match loop in LoopRx.Matches(body))
        {
            var open = mem.Body + body.IndexOf('(', loop.Index);
            var close = SourceScanner.FindClose(m, open);
            if (close < 0) continue;
            var begin = Next(m, close + 1);
            if (At(m, begin) != '{') continue;
            var end = SourceScanner.FindClose(m, begin);
            if (end < 0) continue;
            var name = loop.Groups["name"].Value;
            var n = Regex.Escape(name);
            if (!Regex.IsMatch(m.Substring(begin, end - begin), @"(?<![\w.@])" + n + @"\s*(?:(?:[-+*/]|\?\?)?=(?![=>])|\+\+|--)|(?:\+\+|--)\s*" + n + @"(?![\w])")) continue;
            var item = name.TrimStart('@') + "Item" + open;
            f.Edits.Add((mem.Body + loop.Groups["name"].Index, name.Length, item));
            f.Edits.Add((begin + 1, 0, $" {loop.Groups["type"].Value} {name} = {item};"));
        }
    }

    // Apex keeps fields and methods in separate namespaces; C# does not.
    private static void RenameClashingFields(World w)
    {
        var own = new Dictionary<string, HashSet<TypeDecl>>();
        var inherited = new Dictionary<string, HashSet<TypeDecl>>();
        void Add(Dictionary<string, HashSet<TypeDecl>> d, string n, TypeDecl t)
        {
            if (!d.TryGetValue(n, out var s)) d[n] = s = new();
            s.Add(t);
        }

        foreach (var t in w.All.Where(t => t.Kind == "class"))
        {
            var methods = new HashSet<string>(t.Members.Where(x => x.IsMethod && !x.IsCtor && x.Name != null).Select(x => x.Name));
            foreach (var x in t.Members.Where(x => !x.IsMethod && x.Name != null))
                if (methods.Contains(x.Name) && !x.Name.StartsWith("__")) Add(own, x.Name, t);
            var b = w.Base(t);
            if (b == null) continue;
            foreach (var n in methods)
            {
                var field = w.Lookup(b, n, false).FirstOrDefault();
                if (field != null && !field.Has("static") && w.Lookup(t, n, false).FirstOrDefault() == field) Add(inherited, n, t);
            }
        }

        foreach (var (name, owners) in inherited)
            foreach (var t in owners)
                foreach (var mem in t.Members.Where(x => x.Body >= 0))
                {
                    if (mem.Params.Any(p => p.Name == name) || BodyLocals(t.File.Mask, mem).Any(l => l.Name == name)) continue;
                    foreach (Match x in Regex.Matches(mem.BodyText, @"(?<![\w@])" + Regex.Escape(name) + @"(?![\w])"))
                    {
                        var at = mem.Body + x.Index;
                        var m = t.File.Mask;
                        var b = At(m, Prev(m, at - 1));
                        if (At(m, Next(m, at + x.Length)) == '(' || IsNamedArg(m, mem.Body, at, x.Length)) continue;
                        if (b == '.')
                        {
                            var dot = Prev(m, at - 1);
                            var recvAt = dot - 4;
                            if (WordBefore(m, dot) == "this" && recvAt >= 0 && At(m, Prev(m, recvAt - 1)) != '.') t.File.Edits.Add((recvAt, 4, "base"));
                            continue;
                        }

                        if (Id(b) && WordBefore(m, at) is not ("return" or "in" or "else")) continue;
                        t.File.Edits.Add((at, 0, "base."));
                    }
                }

        foreach (var (name, owners) in own)
        {
            var rx = new Regex(@"(?<![\w@])" + Regex.Escape(name) + @"(?![\w])");
            var renamed = name + "_field";
            var roots = new HashSet<TypeDecl>(owners.Select(o => o.Root));
            bool Owns(TypeDecl t) => t != null && w.Chain(t).Any(owners.Contains);
            // A subclass field that hides the renamed one must keep hiding it.
            foreach (var t in w.All.Where(t => t.Kind == "class" && !owners.Contains(t) && Owns(t) && t.Members.Any(x => !x.IsMethod && x.Name == name)).ToList())
                owners.Add(t);
            foreach (var t in w.All.Where(t => t.Kind == "class" && (roots.Contains(t.Root) || t.File.Code.Contains(name))))
            {
                var f = t.File;
                var m = f.Mask;
                var mine = Owns(t);
                foreach (var mem in t.Members)
                {
                    if (mem.Name == name && !mem.IsMethod && owners.Contains(t)) f.Edits.Add((mem.NameAt, name.Length, renamed));
                    var from = mem.IsCtor && mem.Body >= 0 ? mem.ParenEnd + 1 : mem.Body >= 0 ? mem.Body : mem.IsMethod ? -1 : mem.Start + mem.Header.IndexOf('=');
                    if (from < 0 || (!mem.IsMethod && mem.Body < 0 && !mem.Header.Contains('='))) continue;
                    var to = mem.Last;
                    var hits = rx.Matches(m.Substring(from, to - from));
                    if (hits.Count == 0) continue;
                    var locals = mem.Body >= 0 ? BodyLocals(m, mem) : new();
                    var shadowed = mem.Params.Any(p => p.Name == name);
                    foreach (Match x in hits)
                    {
                        var at = from + x.Index;
                        if (At(m, Next(m, at + x.Length)) == '(') continue;
                        var bi = Prev(m, at - 1);
                        if (At(m, bi) == '.')
                        {
                            var recv = WordBefore(m, At(m, bi - 1) == '?' ? bi - 1 : bi);
                            bool hit;
                            if (recv is "this" or "base") hit = mine;
                            else
                            {
                                var type = mem.Params.FirstOrDefault(p => p.Name == recv).Type;
                                if (type == null && mem.Body >= 0)
                                {
                                    var l = locals.LastOrDefault(l => l.Name == recv && l.At < at);
                                    if (l.Name != null) type = m.Substring(l.Start, l.At - l.Start).Trim();
                                }

                                var recvAt = Prev(m, (At(m, bi - 1) == '?' ? bi - 1 : bi) - 1) - recv.Length + 1;
                                var dot = recv.Length > 0 ? Prev(m, recvAt - 1) : -1;
                                if (type == null && At(m, dot) == '.' && w.Find(WordBefore(m, dot), t) is { } holder && w.Lookup(holder, recv, false).FirstOrDefault() is { } held)
                                    hit = Owns(w.Find(held.Type, held.Owner));
                                else
                                {
                                    type ??= FieldHere(w, t, recv)?.Type;
                                    hit = type != null ? Owns(w.Find(type, t)) : recv.Length > 0 && Owns(w.Find(recv, t));
                                }
                            }

                            if (hit) f.Edits.Add((at, x.Length, renamed));
                            continue;
                        }

                        if (!mine || shadowed || locals.Any(l => l.Name == name && l.At <= at && l.At > mem.Body)) continue;
                        if (IsNamedArg(m, from, at, x.Length)) continue;
                        f.Edits.Add((at, x.Length, renamed));
                    }
                }
            }
        }
    }

    // ---------- nullable enums ----------

    private static readonly HashSet<string> SystemEnums = new()
    {
        "LoggingLevel", "TriggerOperation", "RoundingMode", "AccessType", "DisplayType", "SoapType", "JSONToken", "Quiddity", "SObjectDescribeOptions", "DomainType", "ApplicationReadWriteMode"
    };

    private static readonly Regex TypePathRx = new(@"(?<![\w.@:])(?:global::)?@?[A-Za-z_]\w*(?:\.@?[A-Za-z_]\w*)*");

    private static bool IsEnumType(World w, string path, TypeDecl scope)
    {
        var simple = path.Substring(path.LastIndexOf('.') + 1);
        if (simple == "AccessLevel" && path.EndsWith("System.AccessLevel")) return true;
        if (simple == "FormulaReturnType" && path.EndsWith("FormulaEval.FormulaReturnType")) return true;
        var d = w.Find(path, scope);
        if (d != null) return d.Kind == "enum";
        if (!SystemEnums.Contains(simple)) return false;
        return path == simple || Strip(path) == simple;
    }

    public static void MakeEnumsNullable(IEnumerable<TranspileResult> results, string ns)
    {
        if (string.Equals(ns, "Moxygen", StringComparison.OrdinalIgnoreCase)) return;
        var files = results.Where(r => r.Success).Select(r => r.OutputPath).Distinct().Select(f => new Src(f, File.ReadAllText(f), false)).ToList();
        MakeEnumsNullable(new World(files));
        foreach (var f in files)
            if (f.Edits.Count > 0) File.WriteAllText(f.Path, Apply(f.Code, f.Edits));
    }

    private static int EnclosingGeneric(string m, int i)
    {
        var depth = 0;
        for (; i >= 0; i--)
        {
            var c = m[i];
            if (c == '>') depth++;
            else if (c == '<') { if (depth-- == 0) return i; }
            else if (!(Id(c) || char.IsWhiteSpace(c) || c is '.' or ',' or '?' or ':' or '@')) return -1;
        }

        return -1;
    }

    private static void MakeEnumsNullable(World w)
    {
        var names = new HashSet<string>(SystemEnums) { "AccessLevel", "FormulaReturnType" };
        foreach (var t in w.All.Where(t => t.Kind == "enum")) names.Add(t.Name.TrimStart('@'));

        foreach (var f in w.All.Select(t => t.File).Distinct())
        {
            var m = f.Mask;
            var types = f.Types;
            foreach (Match x in TypePathRx.Matches(m))
            {
                var path = x.Value;
                var simple = path.Substring(path.LastIndexOf('.') + 1).TrimStart('@');
                if (!names.Contains(simple)) continue;
                var end = x.Index + x.Length;
                var ai = Next(m, end);
                var a = At(m, ai);
                var bi = Prev(m, x.Index - 1);
                var b = At(m, bi);
                if (a is '.' or '(' or '?' or '{' or ':' or '=' or '[' or ';' && !(a == '[' && At(m, ai + 1) == ']')) continue;
                if (b == '.') continue;
                TypeDecl scope = null;
                foreach (var t in types) if (t.Open < x.Index && x.Index < t.Close) scope = t;
                if (scope == null || scope.Kind == "enum" || !IsEnumType(w, path, scope)) continue;

                // A class literal is a System.Type even inside a class with an enum named Type.
                if (path == "Type" && a == ')' && b == '(' && Regex.IsMatch(m.Substring(ai, Math.Min(12, m.Length - ai)), @"^\)\s*typeof\("))
                {
                    f.Edits.Add((x.Index, x.Length, Rt + "Type"));
                    continue;
                }

                var prev = Id(b) ? WordBefore(m, x.Index) : "";
                if (Id(a) || a == '@')
                {
                    var next = WordAt(m, a == '@' ? ai + 1 : ai);
                    if (next is "is" or "as" or "in" or "when" or "and" or "or" or "with") continue;
                    if (prev.Length > 0 && !Modifiers.Contains(prev)) continue;
                    if (b is ')' or ']') continue;
                    if (Regex.IsMatch(m.Substring(Math.Max(0, x.Index - 40), Math.Min(40, x.Index)), @"\bconst\s+$")) continue;
                    f.Edits.Add((end, 0, "?"));
                    var decl = Regex.Match(m.Substring(end, Math.Min(120, m.Length - end)), @"^\s+@?\w+\s*;");
                    if (decl.Success && prev.Length == 0 && b is ';' or '{' or '}' or ':' && scope.Members.Any(k => k.Body >= 0 && k.Body < x.Index && x.Index < k.BodyEnd))
                        f.Edits.Add((end + decl.Length - 1, 0, " = null"));
                    continue;
                }

                if (a == '[' ) { f.Edits.Add((end, 0, "?")); continue; }

                if (b == '(' && a == ')')
                {
                    if (Id(At(m, bi - 1)) || At(m, bi - 1) is ')' or ']') continue;
                    var n = At(m, Next(m, ai + 1));
                    if (Id(n) || n is '(' or '@') f.Edits.Add((end, 0, "?"));
                    continue;
                }

                if (b is '<' or ',' && a is '>' or ',')
                {
                    var open = b == '<' ? bi : EnclosingGeneric(m, bi);
                    if (open < 0 || GenericClose(m, open) < 0) continue;
                    var head = WordBefore(m, open);
                    if (head is "Values" or "ValueOf")
                    {
                        if (head == "Values" && Regex.IsMatch(m.Substring(Math.Max(0, open - 30), Math.Min(30, open)), @"(?:ApexEnums|ApexEnumMethods)\.Values$"))
                            f.Edits.Add((open - 6, 6, "NullableValues"));
                        continue;
                    }

                    f.Edits.Add((end, 0, "?"));
                }
            }
        }
    }
}
