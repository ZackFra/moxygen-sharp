using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Apex language semantics that the generated C# does not carry on its own.
internal static partial class LanguageCompatSupport
{
    private const string Rt = "global::Apex.System.";
    private const string InitName = "moxygenInstanceInit";

    private static readonly HashSet<string> Modifiers = new(StringComparer.OrdinalIgnoreCase)
    {
        "public", "private", "protected", "internal", "global", "static", "readonly", "virtual", "override", "abstract",
        "new", "sealed", "const", "final", "transient", "webservice", "testmethod", "partial", "volatile", "async",
        "with", "without", "inherited", "sharing"
    };

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue",
        "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern", "false", "finally",
        "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
        "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string",
        "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort",
        "using", "virtual", "void", "volatile", "while", "var", "when", "where", "get", "set", "value", "nameof", "global",
        "init", "partial", "async", "await", "yield", "dynamic", "not", "and", "or", "record"
    };

    private sealed class TypeDecl
    {
        public string Kind, Name, Header;
        public int Open, Close;
        public TypeDecl Outer;
        public List<Member> Members = new();
        public string Qualified => Outer == null ? Name : Outer.Qualified + "." + Name;
    }

    private sealed class Member
    {
        public int Start, End, Body = -1, BodyEnd = -1, Paren = -1, ParenEnd = -1;
        public string Header, Name, Type;
        public List<string> Mods = new();
        public bool IsMethod => Paren >= 0;
        public bool IsProperty => !IsMethod && Body >= 0;
        public bool Has(string mod) => Mods.Contains(mod, StringComparer.OrdinalIgnoreCase);
    }

    private static bool Enabled(string ns) => !string.Equals(ns, "Moxygen", StringComparison.OrdinalIgnoreCase);

    // ---------- structure ----------

    private static readonly Regex TypeRx = new(@"(?<![\w.@])(?<kind>class|interface|enum|struct)\s+(?<name>@?\w+)", RegexOptions.IgnoreCase);

    private static List<TypeDecl> Scan(string masked, bool apex)
    {
        var found = new List<TypeDecl>();
        ScanScope(masked, 0, masked.Length, null, apex, found);
        return found;
    }

    private static int SkipAttributes(string m, int i, int end, bool apex)
    {
        while (true)
        {
            i = SourceScanner.NextNonSpace(m, i);
            if (i >= end) return i;
            if (!apex && m[i] == '[')
            {
                var c = SourceScanner.FindClose(m, i);
                if (c < 0) return i;
                i = c + 1;
            }
            else if (apex && m[i] == '@')
            {
                i++;
                while (i < end && (SourceScanner.IsIdent(m[i]) || m[i] == '.')) i++;
                var n = SourceScanner.NextNonSpace(m, i);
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

    private static void ScanScope(string m, int start, int end, TypeDecl owner, bool apex, List<TypeDecl> found)
    {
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
                    var decl = new TypeDecl { Kind = t.Groups["kind"].Value.ToLowerInvariant(), Name = t.Groups["name"].Value, Header = header, Open = j, Close = bodyEnd, Outer = owner };
                    found.Add(decl);
                    if (decl.Kind != "enum") ScanScope(m, j + 1, bodyEnd, decl, apex, found);
                    i = bodyEnd + 1;
                    continue;
                }

                if (owner == null)
                {
                    ScanScope(m, j + 1, bodyEnd, null, apex, found);
                    i = bodyEnd + 1;
                    continue;
                }
            }

            if (owner != null && (j > s || bodyEnd >= 0))
            {
                var member = new Member { Start = s, End = j, Header = header, Body = bodyEnd >= 0 ? j : -1, BodyEnd = bodyEnd, Paren = paren, ParenEnd = parenEnd };
                Parse(member, m);
                owner.Members.Add(member);
            }

            i = (bodyEnd >= 0 ? bodyEnd : j) + 1;
        }
    }

    private static void Parse(Member member, string m)
    {
        var head = member.IsMethod ? m.Substring(member.Start, member.Paren - member.Start) : member.Header;
        var eq = head.IndexOf('=');
        if (eq >= 0) head = head.Substring(0, eq);
        head = head.Trim();
        while (true)
        {
            var w = Regex.Match(head, @"^(\w+)\s+");
            if (!w.Success || !Modifiers.Contains(w.Groups[1].Value)) break;
            member.Mods.Add(w.Groups[1].Value);
            head = head.Substring(w.Length);
        }

        var name = Regex.Match(head, @"^(?:(?<type>.*?)(?:\s+|(?<=[>\]])))?(?<name>@?\w+)\s*(?:,.*)?$", RegexOptions.Singleline);
        if (!name.Success) return;
        member.Name = name.Groups["name"].Value;
        member.Type = name.Groups["type"].Value.Trim();
    }

    private static string Apply(string text, List<(int, int, string)> edits) => SourceScanner.Apply(text, edits);

    // ---------- preprocessing ----------

    public static string Preprocess(string apex, string ns)
    {
        if (!Enabled(ns) || string.IsNullOrEmpty(apex)) return apex;
        apex = MarkStaticInit(SetOnlyProperties(QualifyShadowEnums(LowerLateChains(DropPlusStatements(apex)))));
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (var type in Scan(m, true).Where(t => t.Kind == "class"))
        {
            var blocks = type.Members.Where(b => b.Body >= 0 && b.Header.Trim().Length == 0).ToList();
            var calls = new StringBuilder();
            var moved = MoveInstanceInitializers(apex, m, type, edits);
            // Assigned inline so that final fields can be set too.
            if (moved != null) calls.Append(moved);

            if (blocks.Count == 0 && moved == null && !PlainEarlyInit(type)) continue;
            LoosenBlockFinals(type, blocks, m, edits);
            for (var k = 0; k < blocks.Count; k++)
            {
                edits.Add((blocks[k].Body, 0, $"private void {InitName}{k}() "));
                calls.Append($" {InitName}{k}();");
            }

            var ctors = type.Members.Where(c => c.IsMethod && c.Body >= 0 && string.IsNullOrEmpty(c.Type) &&
                string.Equals(c.Name, type.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (ctors.Count == 0)
            {
                edits.Add((type.Close, 0, $"\npublic {type.Name}() {{{ImplicitCtorMark(type)}{calls} }}\n"));
            }

            if (ctors.Count > 0) calls.Insert(0, EarlyInitMark(type, moved, blocks.Count));
            foreach (var c in ctors)
            {
                var first = SourceScanner.NextNonSpace(m, c.Body + 1);
                var chain = Regex.Match(m.Substring(first, Math.Min(20, m.Length - first)), @"^(this|super)\s*\(", RegexOptions.IgnoreCase);
                if (!chain.Success) { edits.Add((c.Body + 1, 0, calls.ToString())); continue; }
                if (chain.Groups[1].Value.Equals("this", StringComparison.OrdinalIgnoreCase)) continue;
                var close = SourceScanner.FindClose(m, first + chain.Length - 1);
                var semi = close < 0 ? -1 : m.IndexOf(';', close);
                if (semi > 0) edits.Add((semi + 1, 0, calls.ToString()));
            }
        }

        return Apply(apex, edits);
    }

    // Apex instance field initializers may call instance methods; C# only allows that in a constructor.
    private static string MoveInstanceInitializers(string apex, string m, TypeDecl type, List<(int, int, string)> edits)
    {
        var methods = type.Members.Where(x => x.IsMethod && x.Name != null && !string.IsNullOrEmpty(x.Type)).ToLookup(x => x.Name, StringComparer.OrdinalIgnoreCase);
        var fields = type.Members.Where(x => !x.IsMethod && x.Name != null && !x.Has("static")).Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool UsesInstance(string expr)
        {
            if (fields.Count > 0)
                foreach (Match v in Regex.Matches(expr, @"(?<![\w.@])([A-Za-z_]\w*)(?![\w])(?!\s*(?:\(|<(?![\s\d])))"))
                {
                    if (!fields.Contains(v.Groups[1].Value)) continue;
                    var lead = expr.Substring(0, v.Index).TrimEnd();
                    var tail = expr.Substring(v.Index + v.Length).TrimStart();
                    if (Regex.IsMatch(lead, @"\b(new|instanceof)$", RegexOptions.IgnoreCase) || lead.EndsWith('<') || tail.StartsWith('>')) continue;
                    if (Regex.IsMatch(tail, @"^=(?![=>])")) continue;
                    if (lead.EndsWith('(') && tail.StartsWith(')') && tail.Length > 1 && Regex.IsMatch(tail, @"^\)\s*[\w(']")) continue;
                    return true;
                }

            if (Regex.IsMatch(expr, @"(?<![\w.])this\s*\.", RegexOptions.IgnoreCase)) return true;
            foreach (Match c in Regex.Matches(expr, @"(?<![\w.])(?<!\bnew\s+)([A-Za-z_]\w*)\s*\(", RegexOptions.IgnoreCase))
            {
                var overloads = methods[c.Groups[1].Value].ToList();
                if (overloads.Count > 0 && overloads.All(o => !o.Has("static"))) return true;
            }

            return false;
        }

        StringBuilder moved = null;
        var movedNames = new List<string>();
        foreach (var f in type.Members)
        {
            if (f.IsMethod || f.Body >= 0 || f.Name == null || string.IsNullOrEmpty(f.Type) || f.Has("static")) continue;
            var eq = f.Header.IndexOf('=');
            if (eq < 0) continue;
            var expr = f.Header.Substring(eq + 1);
            if (SourceScanner.SplitArgs(f.Header, false).Count != 1)
            {
                var parts = SourceScanner.SplitArgs(f.Name + " =" + apex.Substring(f.Start + eq + 1, f.End - f.Start - eq - 1), false);
                var maskedParts = parts.Select(x => SourceScanner.Mask(x, false)).ToList();
                if (!maskedParts.All(x => Regex.IsMatch(x, @"^\w+\s*=")) || !maskedParts.Any(x => UsesInstance(x.Substring(x.IndexOf('=') + 1)))) continue;
                moved ??= new StringBuilder();
                foreach (var part in parts)
                {
                    var cut = part.IndexOf('=');
                    var pn = part.Substring(0, cut).Trim();
                    movedNames.Add(pn);
                    moved.Append($" this.{pn} = {part.Substring(cut + 1).Trim()};");
                }

                var from0 = f.Start + eq;
                edits.Add((from0, f.End - from0, ", " + string.Join(", ", parts.Skip(1).Select(x => x.Substring(0, x.IndexOf('=')).Trim()))));
                continue;
            }

            if (!UsesInstance(expr) && !movedNames.Any(n => Regex.IsMatch(expr, @"(?<![\w.])" + Regex.Escape(n) + @"\b", RegexOptions.IgnoreCase))) continue;
            moved ??= new StringBuilder();
            movedNames.Add(f.Name);
            var at = f.Start + eq;
            moved.Append($" this.{f.Name} = {apex.Substring(at + 1, f.End - at - 1).Trim()};");
            edits.Add((at, f.End - at, ""));
        }

        return moved?.ToString();
    }

    // ---------- postprocessing ----------

    public static void Postprocess(IEnumerable<TranspileResult> results, string csharpDir, string ns)
    {
        if (!Enabled(ns)) return;
        var files = results.Where(r => r.Success).Select(r => r.OutputPath).Distinct().ToList();
        var codes = files.ToDictionary(f => f, File.ReadAllText);
        var symbols = new Symbols();
        foreach (var file in Directory.GetFiles(csharpDir, "*.cs"))
        {
            symbols.Add(codes.TryGetValue(file, out var code) ? code : File.ReadAllText(file), codes.ContainsKey(file));
        }

        WidenNullCheckedFields(codes, symbols);
        foreach (var file in files)
        {
            var code = codes[file];
            var updated = NameResolutionSupport.Active ? code : FixCase(code, symbols);
            updated = RewriteEnums(updated, symbols);
            updated = RewriteEnumSafeCalls(updated, symbols);
            updated = RenameReusedLoopVariables(updated);
            updated = RenameReusedBlockLocals(updated);
            updated = ApexTranspiler.ExtendStringCasts(updated);
            updated = RewriteExactEquality(updated);
            updated = RewriteStringOrder(updated, symbols);
            updated = RewriteCatches(updated);
            updated = RewriteMembers(updated);
            updated = updated.Replace("using Apex.ApexSharp.Extensions;", "using Apex.ApexSharp.StrictExtensions;");
            if (updated.Contains("using Apex.ApexSharp.StrictExtensions;")) updated = "using Apex.ApexSharp.Extensions;\n" + updated;
            if (updated != code) File.WriteAllText(file, updated);
        }
    }

    // ---------- members ----------

    private static string RewriteMembers(string code)
    {
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (var type in Scan(m, false).Where(t => t.Kind == "class"))
        {
            foreach (var member in type.Members)
            {
                if (member.Name == null) continue;
                var isCtor = member.IsMethod && string.IsNullOrEmpty(member.Type) && member.Name == type.Name;
                if (isCtor && member.Has("static")) continue;
                if (!isCtor && string.IsNullOrEmpty(member.Type)) continue;
                if (!isCtor && !Regex.IsMatch(member.Type, @"^[A-Za-z_@][\w.@:<>,\s?\[\]]*$")) continue;

                var prefix = "";
                if (!member.Has("public") && !member.Has("private") && !member.Has("protected") && !member.Has("internal") && !member.Name.StartsWith(InitName))
                {
                    prefix = "public ";
                }

                if (member.IsProperty && RewriteProperty(code, m, type, member, prefix, edits)) continue;
                if (prefix.Length > 0) edits.Add((member.Start, 0, prefix));

                if (isCtor && member.Body >= 0 && !m.Substring(member.ParenEnd, member.Body - member.ParenEnd).Contains(':'))
                {
                    var first = SourceScanner.NextNonSpace(m, member.Body + 1);
                    var chain = Regex.Match(m.Substring(first, Math.Min(12, m.Length - first)), @"^(this|base)\s*\(");
                    if (!chain.Success) continue;
                    var open = first + chain.Length - 1;
                    var close = SourceScanner.FindClose(m, open);
                    if (close < 0) continue;
                    var semi = SourceScanner.NextNonSpace(m, close + 1);
                    if (m[semi] != ';') continue;
                    edits.Add((member.ParenEnd + 1, 0, $" : {chain.Groups[1].Value}{code.Substring(open, close - open + 1)}"));
                    edits.Add((first, semi - first + 1, ""));
                }
            }

            BridgeBatch(m, type, edits);
        }

        return Apply(code, edits);
    }

    private static void BridgeBatch(string m, TypeDecl type, List<(int, int, string)> edits)
    {
        var iface = Regex.Match(type.Header, @"(?<iface>(?:Database\.)?Batchable)<(?<t>[\w.]+)>");
        if (!iface.Success) return;
        var declared = iface.Groups["t"].Value;
        var executes = type.Members.Where(x => x.IsMethod && x.Name == "execute" && !x.Has("static")).ToList();
        // An overload that already matches the interface needs no bridge.
        if (executes.Any(x => Regex.IsMatch(m.Substring(x.Paren + 1, x.ParenEnd - x.Paren - 1), @"^\s*(?:Database\.)?BatchableContext\s+\S+\s*,\s*List<\s*" + Regex.Escape(declared) + @"\s*>"))) return;
        foreach (var member in executes)
        {
            var args = SourceScanner.SplitArgs(m.Substring(member.Paren + 1, member.ParenEnd - member.Paren - 1), true);
            if (args.Count != 2) continue;
            var ctx = Regex.Match(args[0], @"^((?:Database\.)?BatchableContext)\s");
            var list = Regex.Match(args[1], @"^List<\s*([\w.]+)\s*>\s");
            if (!ctx.Success || !list.Success || list.Groups[1].Value == declared) continue;
            var name = iface.Groups["iface"].Value;
            var ctxType = name.StartsWith("Database.") ? "Database.BatchableContext" : "BatchableContext";
            edits.Add((type.Close, 0, $"\nvoid {name}<{declared}>.execute({ctxType} __context, List<{declared}> __scope) {{ execute(__context, {Rt}ApexBatch.Scope<{declared}, {list.Groups[1].Value}>(__scope)); }}\n"));
            return;
        }
    }

    private static bool RewriteProperty(string code, string m, TypeDecl type, Member member, string prefix, List<(int, int, string)> edits)
    {
        if (member.Has("abstract")) return false;
        var accessors = new List<(string Kind, string Mods, int Body, int End)>();
        var i = member.Body + 1;
        while (true)
        {
            var a = Regex.Match(m.Substring(i, member.BodyEnd - i), @"^\s*(?<mods>(?:(?:public|private|protected|internal)\s+)*)(?<kind>get|set|init)\s*(?<open>[;{])");
            if (!a.Success) break;
            var at = i + a.Groups["open"].Index;
            if (m[at] == ';') { accessors.Add((a.Groups["kind"].Value, a.Groups["mods"].Value, -1, -1)); i = at + 1; continue; }
            var close = SourceScanner.FindClose(m, at);
            if (close < 0) return false;
            accessors.Add((a.Groups["kind"].Value, a.Groups["mods"].Value, at, close));
            i = close + 1;
        }

        if (accessors.Count == 0 || accessors.All(a => a.Body < 0) || m.Substring(i, member.BodyEnd - i).Trim().Length > 0) return false;

        var name = member.Name;
        var owner = member.Has("static") ? Regex.Escape(type.Name) : "this";
        var self = new Regex(@"(?:(?<![\w.])" + owner + @"\s*\.\s*|(?<![\w.@]))" + Regex.Escape(name) + @"(?![\w])(?!\s*\()", RegexOptions.IgnoreCase);
        var referenced = false;
        foreach (var a in accessors.Where(a => a.Body >= 0))
        {
            foreach (Match r in self.Matches(m.Substring(a.Body, a.End - a.Body)))
            {
                var at = a.Body + r.Index;
                var before = SourceScanner.PrevNonSpace(m, at - 1);
                var after = SourceScanner.NextNonSpace(m, at + r.Length);
                // Skip named arguments in object initializers.
                if (m[before] is '{' or ',' && m[after] == '=' && m[after + 1] != '=' && InInitializer(m, a.Body, at)) continue;
                if (InTypePosition(m, before, after)) continue;
                referenced = true;
            }
        }

        if (!referenced && accessors.All(a => a.Body >= 0)) return false;

        var index = type.Members.IndexOf(member);
        var backing = "_" + name.TrimStart('@');
        var existing = index > 0 && type.Members[index - 1].Name == backing && !type.Members[index - 1].IsMethod && !type.Members[index - 1].IsProperty;
        var sb = new StringBuilder();
        if (!existing)
        {
            backing = "__backing_" + name.TrimStart('@');
            sb.Append($"[{Rt}ApexReference.Transient] private {(member.Has("static") ? "static " : "")}{member.Type} {backing};\n");
        }

        sb.Append(prefix).Append(code, member.Start, member.Body - member.Start).Append("{ ");
        foreach (var a in accessors)
        {
            sb.Append(a.Mods).Append(a.Kind).Append(' ');
            if (a.Body < 0)
            {
                sb.Append(a.Kind == "get" ? $"{{ return {backing}; }} " : $"{{ {backing} = value; }} ");
                continue;
            }

            var local = new List<(int, int, string)>();
            foreach (Match r in self.Matches(m.Substring(a.Body, a.End - a.Body)))
            {
                var at = a.Body + r.Index;
                var before = SourceScanner.PrevNonSpace(m, at - 1);
                var after = SourceScanner.NextNonSpace(m, at + r.Length);
                if (m[before] is '{' or ',' && m[after] == '=' && m[after + 1] != '=' && InInitializer(m, a.Body, at)) continue;
                if (InTypePosition(m, before, after)) continue;
                local.Add((r.Index, r.Length, backing));
            }

            sb.Append(Apply(code.Substring(a.Body, a.End - a.Body + 1), local)).Append(' ');
        }

        sb.Append('}');
        edits.Add((member.Start, member.BodyEnd - member.Start + 1, sb.ToString()));
        return true;
    }

    // A type named like the property, as in Example.class inside property example.
    private static bool InTypePosition(string m, int before, int after)
    {
        if (m[before] == '<' && m[after] == '>' && before >= 6 && m.Substring(before - 6, 6).EndsWith(".query")) return true;
        if (m[before] != '(') return false;
        if (before >= 6 && m.Substring(before - 6, 6) == "typeof") return true;
        if (m[after] != ')') return false;
        var next = SourceScanner.NextNonSpace(m, after + 1);
        var prior = SourceScanner.PrevNonSpace(m, before - 1);
        return next < m.Length && (m[next] == '(' || (SourceScanner.IsIdent(m[next]) && !char.IsDigit(m[next]) && !Regex.IsMatch(m.Substring(next, Math.Min(5, m.Length - next)), @"^(is|as)\b"))) && (prior < 0 || !SourceScanner.IsIdent(m[prior]) || m.Substring(0, prior + 1).EndsWith("return"));
    }

    private static readonly Regex EnumSafeRx = new(@"\?\.\s*(?<fn>name|ordinal)\s*\(\s*\)");

    private static string RewriteEnumSafeCalls(string code, Symbols symbols)
    {
        if (!code.Contains("?.")) return code;
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        var floor = 0;
        foreach (Match c in EnumSafeRx.Matches(m))
        {
            var fn = c.Groups["fn"].Value;
            if (symbols.UserMethods.Exact.Contains(fn)) continue;
            var start = LeftOperand(m, c.Index);
            if (start >= c.Index || start < floor) continue;
            var recv = m.Substring(start, c.Index - start);
            if (recv.Contains('=') || recv.Contains('<') && !recv.Contains('>') || recv.Contains('!') || recv.Contains('+') || recv.Contains('-')) continue;
            var helper = fn == "name" ? "Name" : "Ordinal";
            edits.Add((start, 0, $"{Rt}ApexEnumSafe.{helper}("));
            edits.Add((c.Index, c.Length, ")"));
            if (fn == "name" && Wide8ACompat.SafeChain(m, start, c.Index + c.Length) is var dot and >= 0) edits.Add((dot, 0, "?"));
            floor = c.Index + c.Length;
        }

        return Apply(code, edits);
    }

    private static readonly Regex ForeachRx = new(@"\bforeach\s*\(\s*[\w.<>,\s\[\]?]+?\s+(?<name>@?[A-Za-z_]\w*)\s+in\b");

    // Apex lets a method declare a local after a loop variable of the same name went out of scope.
    private static readonly Regex ForRx = new(@"\bfor\s*\(\s*[\w.?]+\s+(?<name>[A-Za-z_]\w*)\s*=(?!=)");

    private static string RenameReusedLoopVariables(string code)
    {
        if (!code.Contains("for")) return code;
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (var member in Scan(m, false).SelectMany(t => t.Members).Where(x => x.Body >= 0))
        {
            var body = m.Substring(member.Body, member.BodyEnd - member.Body);
            if (!body.Contains("for")) continue;
            foreach (Match loop in ForeachRx.Matches(body).Concat(ForRx.Matches(body)))
            {
                var open = member.Body + body.IndexOf('(', loop.Index);
                var close = SourceScanner.FindClose(m, open);
                if (close < 0) continue;
                var begin = SourceScanner.NextNonSpace(m, close + 1);
                if (begin >= member.BodyEnd || m[begin] != '{') continue;
                var end = SourceScanner.FindClose(m, begin);
                if (end < 0) continue;
                var name = loop.Groups["name"].Value;
                if (loop.Groups[0].Value[3] != 'e')
                {
                    var header = m.Substring(open + 1, close - open - 1);
                    if (header.Split(';')[0].Contains(',')) continue;
                    if (!Locals(m, end + 1, member.BodyEnd).Any(l => l.Name == name && Encloses(m, member.Body, open, l.At))) continue;
                    begin = open + 1;
                }
                // Foreach variables are often copied into a local at the top of the body.
                var copy = Regex.Match(m.Substring(begin, end - begin), @"^\{\s*[\w.<>,\s\[\]?]+?\s+(?<copy>[A-Za-z_]\w*)\s*=\s*" + Regex.Escape(name) + ";");
                if (copy.Success) name = copy.Groups["copy"].Value;
                var later = Locals(m, end + 1, member.BodyEnd).FirstOrDefault(l => l.Name == name.TrimStart('@') && Encloses(m, member.Body, open, l.At));
                if (later == null) continue;
                var renamed = name.TrimStart('@') + "Loop" + open;
                if (!copy.Success && begin > close) edits.Add((member.Body + loop.Groups["name"].Index, name.Length, renamed));
                foreach (Match r in Regex.Matches(m.Substring(begin, end - begin), @"(?<![\w.@])" + Regex.Escape(name) + @"(?![\w])(?!\s*\()"))
                {
                    var pos = begin + r.Index;
                    var before = SourceScanner.PrevNonSpace(m, pos - 1);
                    var after = SourceScanner.NextNonSpace(m, pos + r.Length);
                    if (m[before] is '{' or ',' && m[after] == '=' && m[after + 1] != '=' && InInitializer(m, begin, pos)) continue;
                    edits.Add((pos, r.Length, renamed));
                }
            }
        }

        return Apply(code, edits);
    }

    // Apex lets a method declare a local after a nested block declared one of the same name.
    private static string RenameReusedBlockLocals(string code)
    {
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (var member in Scan(m, false).SelectMany(t => t.Members).Where(x => x.Body >= 0))
        {
            var locals = Locals(m, member.Body, member.BodyEnd).Where(l =>
            {
                var next = m[SourceScanner.NextNonSpace(m, l.At + m.Substring(l.At, l.Name.Length + 1).IndexOf(l.Name, StringComparison.Ordinal) + l.Name.Length)];
                if (next is not ('=' or ';')) return false;
                var start = m.LastIndexOf(l.Type, l.At, StringComparison.Ordinal);
                return start > member.Body && m[SourceScanner.PrevNonSpace(m, start - 1)] is '{' or ';' or '}';
            }).ToList();
            foreach (var group in locals.GroupBy(l => l.Name).Where(g => g.Count() > 1))
            {
                var done = -1;
                foreach (var l in group)
                {
                    if (l.At < done) continue;
                    var open = -1;
                    var depth = 0;
                    for (var i = l.At - 1; i > member.Body; i--)
                    {
                        if (m[i] == '}') depth++;
                        else if (m[i] == '{' && depth-- == 0) { open = i; break; }
                    }
                    if (open < 0) continue;
                    var end = SourceScanner.FindClose(m, open);
                    if (end < 0 || !group.Any(o => o.At > end && Encloses(m, member.Body, open, o.At))) continue;
                    done = end;
                    var renamed = l.Name + "Block" + l.At;
                    foreach (Match r in Regex.Matches(m.Substring(l.At, end - l.At), @"(?<![\w.@])" + Regex.Escape(l.Name) + @"(?![\w])(?!\s*\()"))
                    {
                        var pos = l.At + r.Index;
                        var before = SourceScanner.PrevNonSpace(m, pos - 1);
                        var after = SourceScanner.NextNonSpace(m, pos + r.Length);
                        if (m[before] is '{' or ',' && m[after] == '=' && m[after + 1] != '=' && InInitializer(m, open, pos)) continue;
                        edits.Add((pos, r.Length, renamed));
                    }
                }
            }
        }

        return edits.Count == 0 ? code : Apply(code, edits);
    }

    // True when the block holding `later` also holds `inner`.
    private static bool Encloses(string m, int floor, int inner, int later)
    {
        var depth = 0;
        for (var i = later - 1; i > floor; i--)
        {
            if (m[i] == '}') depth++;
            else if (m[i] == '{' && depth-- == 0) return i < inner;
        }

        return true;
    }

    private static bool InInitializer(string m, int floor, int at)
    {
        var depth = 0;
        for (var i = at - 1; i > floor; i--)
        {
            if (m[i] == '}') depth++;
            else if (m[i] == '{')
            {
                if (depth-- > 0) continue;
                var from = Math.Max(floor, i - 200);
                return Regex.IsMatch(m.Substring(from, i - from), @"\bnew\s+[\w.<>,\s]+(?:\([^()]*\))?\s*$");
            }
        }

        return false;
    }

    // ---------- exceptions ----------

    private static readonly Regex CatchRx = new(@"\bcatch\s*\(\s*(?<type>(?:[\w]+\.)*(?:Exception|FinalException|LimitException|ListException|MathException|TypeException|NullPointerException))\s+(?<name>@?\w+)\s*\)\s*\{");

    private static string RewriteCatches(string code)
    {
        if (!code.Contains("catch")) return code;
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        var n = 0;
        foreach (Match c in CatchRx.Matches(m))
        {
            var type = c.Groups["type"].Value;
            if (type.Contains('.') && !type.StartsWith("Apex.System.")) continue;
            var raw = "__caught" + n++;
            edits.Add((c.Index, c.Length, $"catch (global::System.Exception {raw}) when ({Rt}ApexExceptions.Matches<{type}>({raw}))\n{{ {type} {c.Groups["name"].Value} = {Rt}ApexExceptions.As<{type}>({raw});"));
        }

        return Apply(code, edits);
    }

    // ---------- === and !== ----------

    private static string RewriteExactEquality(string code)
    {
        if (!code.Contains("===") && !code.Contains("!==")) return code;
        while (true)
        {
            var m = SourceScanner.Mask(code, true);
            var op = Regex.Match(m, @"(?<![=!<>])(?:===|!==)(?!=)");
            if (!op.Success) return code;
            var left = LeftOperand(m, op.Index);
            var right = RightOperand(m, op.Index + 3);
            var l = code.Substring(left, op.Index - left).Trim();
            var r = code.Substring(op.Index + 3, right - op.Index - 3).Trim();
            if (l.Length == 0 || r.Length == 0) return code;
            var fn = op.Value == "===" ? "Same" : "Different";
            code = code.Substring(0, left) + $"{Rt}ApexReference.{fn}({l}, {r})" + code.Substring(right);
        }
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

    private static bool IsStop(string m, int i)
    {
        var c = m[i];
        var prev = i > 0 ? m[i - 1] : '\0';
        var next = i + 1 < m.Length ? m[i + 1] : '\0';
        switch (c)
        {
            case ';' or ',': return true;
            case '?': return next != '.' && next != '[';
            case ':': return prev != ':' && next != ':';
            case '&': return next == '&' || prev == '&';
            case '|': return next == '|' || prev == '|';
            case '=': return next == '>' || prev is not ('!' or '<' or '>');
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
                // The condition of a braceless if/while/for ends before the operand.
                if (c == ')' && SourceScanner.NextNonSpace(m, i + 1) < op && FindOpen(m, i) is var o && o > 0
                    && Regex.IsMatch(m.Substring(Math.Max(0, o - 12), Math.Min(12, o)), @"(?<![\w.])(?:if|while|for|foreach)\s*$")) break;
                i = FindOpen(m, i) - 1;
                continue;
            }

            if (c == '}')
            {
                var open = FindOpen(m, i);
                if (open < 0) break;
                var from = Math.Max(0, open - 200);
                if (!Regex.IsMatch(m.Substring(from, open - from), @"\bnew\s+[\w.<>,\s\[\]]+(?:\([^()]*\))?\s*$")) break;
                i = open - 1;
                continue;
            }

            if (c is '(' or '[' or '{') break;
            if (c == '<' || c == '>')
            {
                // Keep generic arguments such as new List<A, B>().
                if (c == '>' && i > 0 && SourceScanner.IsIdent(m[i - 1]))
                {
                    var g = Regex.Match(m.Substring(Math.Max(0, i - 200), Math.Min(200, i) + 1), @"\w<[\w.<>,\s?]+>$");
                    if (g.Success) { i -= g.Length - 1; continue; }
                }
            }

            if (IsStop(m, i)) break;
            i--;
        }

        var start = SourceScanner.NextNonSpace(m, i + 1);
        while (true)
        {
            var kw = Regex.Match(m.Substring(start, Math.Max(0, op - start)), @"^(?:return|else|do|case|throw|when|in|yield)\s+");
            if (!kw.Success) return start;
            start += kw.Length;
        }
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
                if (close < 0) return i;
                i = close + 1;
                continue;
            }

            if (c is ')' or ']' or '}') break;
            if (c == '<' && i > 0 && SourceScanner.IsIdent(m[i - 1]))
            {
                var g = Regex.Match(m.Substring(i, Math.Min(200, m.Length - i)), @"^<[\w.<>,\s?]+>(?=\s*[({.\[])");
                if (g.Success) { i += g.Length; continue; }
            }

            if (IsStop(m, i)) break;
            i++;
        }

        return SourceScanner.PrevNonSpace(m, i - 1) + 1;
    }

    // ---------- symbols ----------

    private sealed class Names
    {
        public readonly HashSet<string> Exact = new(StringComparer.Ordinal);
        public readonly Dictionary<string, string> Folded = new(StringComparer.OrdinalIgnoreCase);

        public void Add(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            name = name.TrimStart('@');
            if (!Exact.Add(name)) return;
            // Prefer the camelCase Apex spelling when several exist.
            if (!Folded.TryGetValue(name, out var old) || (char.IsUpper(old[0]) && char.IsLower(name[0]))) Folded[name] = name;
        }

        public string Fix(string name) => Exact.Contains(name) ? null : Folded.TryGetValue(name, out var f) ? f : null;
    }

    private sealed class TypeInfo
    {
        public string Name, Qualified, Kind;
        public bool User;
        public List<string> Bases = new();
        public Names Methods = new(), Fields = new();
        public Dictionary<string, string> FieldTypes = new(StringComparer.Ordinal);
    }

    private sealed class Symbols
    {
        public readonly Dictionary<string, TypeInfo> Types = new(StringComparer.Ordinal);
        public readonly Names Methods = new(), Fields = new(), UserMethods = new(), TypeNames = new();
        public readonly HashSet<string> Enums = new(StringComparer.OrdinalIgnoreCase);

        private static readonly Lazy<Symbols> Runtime = new(LoadRuntime);

        public Symbols(bool withRuntime = true)
        {
            if (!withRuntime) return;
            var rt = Runtime.Value;
            foreach (var kv in rt.Types) Types[kv.Key] = kv.Value;
            foreach (var n in rt.Methods.Exact) Methods.Add(n);
            foreach (var n in rt.Fields.Exact) Fields.Add(n);
            foreach (var n in rt.TypeNames.Exact) TypeNames.Add(n);
            foreach (var e in rt.Enums) Enums.Add(e);
        }

        public TypeInfo Find(string type)
        {
            if (string.IsNullOrEmpty(type)) return null;
            var g = type.IndexOf('<');
            if (g >= 0) type = type.Substring(0, g);
            type = type.Trim().TrimEnd('?');
            if (Types.TryGetValue(type, out var t)) return t;
            var dot = type.LastIndexOf('.');
            return dot >= 0 && Types.TryGetValue(type.Substring(dot + 1), out t) ? t : null;
        }

        public IEnumerable<TypeInfo> Chain(TypeInfo t, int depth = 0)
        {
            if (t == null || depth > 12) yield break;
            yield return t;
            foreach (var b in t.Bases)
            {
                foreach (var x in Chain(Find(b), depth + 1)) yield return x;
            }
        }

        public string Lookup(TypeInfo t, string name, bool method)
        {
            string folded = null;
            foreach (var x in Chain(t))
            {
                var names = method ? x.Methods : x.Fields;
                if (names.Exact.Contains(name)) return name;
                folded ??= names.Fix(name);
            }

            return folded;
        }

        public string FieldType(TypeInfo t, string name)
        {
            foreach (var x in Chain(t))
            {
                if (x.FieldTypes.TryGetValue(name, out var f)) return f;
            }

            return null;
        }

        public void Add(string code, bool user)
        {
            var m = SourceScanner.Mask(code, true);
            foreach (var d in Scan(m, false))
            {
                var info = new TypeInfo { Name = d.Name, Qualified = d.Qualified, Kind = d.Kind, User = user };
                var colon = d.Header.IndexOf(':');
                if (colon >= 0)
                {
                    foreach (var b in SourceScanner.SplitArgs(d.Header.Substring(colon + 1), true))
                    {
                        var bn = Regex.Match(b, @"^[\w.]+").Value;
                        if (bn.Length > 0) info.Bases.Add(bn);
                    }
                }

                if (d.Kind == "enum")
                {
                    Enums.Add(d.Qualified);
                    foreach (var part in m.Substring(d.Open + 1, d.Close - d.Open - 1).Split(','))
                    {
                        var e = part.Split('=')[0].Trim();
                        if (Regex.IsMatch(e, @"^@?\w+$")) { info.Fields.Add(e); Fields.Add(e); }
                    }
                }

                foreach (var mem in d.Members)
                {
                    if (mem.Name == null || string.IsNullOrEmpty(mem.Type)) continue;
                    if (mem.IsMethod)
                    {
                        info.Methods.Add(mem.Name);
                        Methods.Add(mem.Name);
                        if (user) UserMethods.Add(mem.Name);
                    }
                    else
                    {
                        info.Fields.Add(mem.Name);
                        Fields.Add(mem.Name);
                        info.FieldTypes[mem.Name.TrimStart('@')] = mem.Type;
                    }
                }

                Types[d.Qualified] = info;
                if (d.Outer != null) Types.TryAdd(d.Name, info);
                TypeNames.Add(d.Name);
            }
        }

        private static Symbols LoadRuntime()
        {
            var s = new Symbols(false);
            foreach (var n in new[] { "ToString", "Equals", "GetType", "GetHashCode", "GetValueOrDefault", "CompareTo", "HasValue", "Value", "Length", "Count" })
            {
                s.Methods.Add(n);
                s.Fields.Add(n);
            }

            foreach (var e in new[] { "RoundingMode", "AccessType", "Quiddity", "TriggerOperation", "JSONToken", "ApexPages.Severity", "Dom.XmlNodeType", "XmlTag", "DisplayType", "SoapType", "LoggingLevel", "ParentJobResult", "DomainType", "ApplicationReadWriteMode", "Compression.Level", "Compression.Method", "FormulaEval.FormulaReturnType", "Cache.Visibility", "Apex.System.System.AccessLevel", "System.AccessLevel", "Reports.ColumnDataType", "Reports.ColumnSortOrder", "Reports.ReportFormat", "Metadata.MetadataType", "Metadata.DeployStatus", "Metadata.StatusCode", "Metadata.SortOrder", "Metadata.PlatformActionTypeEnum", "Metadata.PlatformActionListContextEnum", "DataSource.AuthenticationCapability", "DataSource.Capability", "DataSource.DataType", "DataSource.FilterType", "DataSource.IdentityType", "DataSource.OrderDirection", "DataSource.QueryAggregation", "DataSource.ReadContext", "ConnectApi.FeedElementType", "ConnectApi.FeedItemVisibilityType", "ConnectApi.MarkupType", "ConnectApi.FeedType" })
            {
                s.Enums.Add(e);
            }

            var dir = AppContext.BaseDirectory;
            var dll = Path.Combine(dir, "MoxygenSharp.Runtime.dll");
            if (!File.Exists(dll))
            {
                // src/MoxygenSharp.Transpiler/bin/<config>/<tfm>/
                var tfm = new DirectoryInfo(dir.TrimEnd(Path.DirectorySeparatorChar));
                var src = tfm.Parent?.Parent?.Parent?.Parent;
                if (src != null) dll = Path.Combine(src.FullName, "MoxygenSharp.Runtime", "bin", tfm.Parent.Name, tfm.Name, "MoxygenSharp.Runtime.dll");
            }

            try
            {
                if (File.Exists(dll)) s.LoadMetadata(dll);
            }
            catch (Exception e) when (e is IOException or BadImageFormatException or InvalidOperationException) { }

            s.Loaded = s.Types.Count > 0;
            return s;
        }

        public bool Loaded = true;
        public bool HasRuntime => Runtime.Value.Loaded;

        private void LoadMetadata(string dll)
        {
            using var stream = File.OpenRead(dll);
            using var pe = new PEReader(stream);
            var md = pe.GetMetadataReader();
            string Simple(string n) { var t = n.IndexOf('`'); return t < 0 ? n : n.Substring(0, t); }
            string Qualify(TypeDefinition t)
            {
                var n = Simple(md.GetString(t.Name));
                return t.GetDeclaringType().IsNil ? n : Qualify(md.GetTypeDefinition(t.GetDeclaringType())) + "." + n;
            }

            foreach (var h in md.TypeDefinitions)
            {
                var t = md.GetTypeDefinition(h);
                var vis = t.Attributes & TypeAttributes.VisibilityMask;
                if (vis is not (TypeAttributes.Public or TypeAttributes.NestedPublic)) continue;
                if (Simple(md.GetString(t.Name)) is "ApexValue" or "ApexBoxing" or "ApexMath" or "ApexValueExtensions" or "ApexInteger" or "ApexLong" or "ApexDecimal" or "ApexDouble" or "ApexBoolean") continue;
                var info = new TypeInfo { Name = Simple(md.GetString(t.Name)), Qualified = Qualify(t), Kind = "class" };
                if (t.BaseType.Kind == HandleKind.TypeDefinition && !t.BaseType.IsNil)
                {
                    info.Bases.Add(Qualify(md.GetTypeDefinition((TypeDefinitionHandle)t.BaseType)));
                }

                foreach (var mh in t.GetMethods())
                {
                    var method = md.GetMethodDefinition(mh);
                    var access = method.Attributes & MethodAttributes.MemberAccessMask;
                    if (access is not (MethodAttributes.Public or MethodAttributes.Family or MethodAttributes.FamORAssem)) continue;
                    var n = md.GetString(method.Name);
                    if (n.StartsWith('.') || (method.Attributes & MethodAttributes.SpecialName) != 0) continue;
                    info.Methods.Add(n);
                    Methods.Add(n);
                }

                foreach (var fh in t.GetFields())
                {
                    var f = md.GetFieldDefinition(fh);
                    var access = f.Attributes & FieldAttributes.FieldAccessMask;
                    if (access is not (FieldAttributes.Public or FieldAttributes.Family or FieldAttributes.FamORAssem)) continue;
                    var n = md.GetString(f.Name);
                    if (n == "value__") continue;
                    info.Fields.Add(n);
                    Fields.Add(n);
                }

                foreach (var ph in t.GetProperties())
                {
                    var n = md.GetString(md.GetPropertyDefinition(ph).Name);
                    info.Fields.Add(n);
                    Fields.Add(n);
                }

                Types.TryAdd(info.Qualified, info);
                Types.TryAdd(info.Name, info);
                TypeNames.Add(info.Name);
            }
        }
    }

    // ---------- enums ----------

    private static readonly Regex EnumCallRx = new(@"(?<![\w.@])(?<target>[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)\s*\.\s*(?<fn>values|valueOf)\s*\(");

    private static string RewriteEnums(string code, Symbols symbols)
    {
        if (!code.Contains("value")) return code;
        var m = SourceScanner.Mask(code, true);
        List<TypeDecl> types = null;
        var edits = new List<(int, int, string)>();
        foreach (Match c in EnumCallRx.Matches(m))
        {
            var target = c.Groups["target"].Value;
            var open = c.Index + c.Length - 1;
            var close = SourceScanner.FindClose(m, open);
            if (close < 0) continue;
            var empty = m.Substring(open + 1, close - open - 1).Trim().Length == 0;
            var isValues = c.Groups["fn"].Value == "values";
            if (isValues != empty) continue;
            types ??= Scan(m, false);

            string resolved = null;
            if (target.Contains('.'))
            {
                resolved = symbols.Enums.FirstOrDefault(e => e.Equals(target, StringComparison.OrdinalIgnoreCase));
                if (resolved == null)
                {
                    var local = types.FirstOrDefault(t => t.Kind == "enum" && t.Qualified.EndsWith("." + target, StringComparison.OrdinalIgnoreCase));
                    resolved = local?.Qualified;
                }
            }
            else
            {
                resolved = types.FirstOrDefault(t => t.Kind == "enum" && t.Name.Equals(target, StringComparison.OrdinalIgnoreCase))?.Name
                    ?? symbols.Enums.FirstOrDefault(e => e.Equals(target, StringComparison.OrdinalIgnoreCase));
                // A variable of the same name wins over the type.
                if (resolved != null && Regex.IsMatch(m, @"(?<![\w.])(?!return\b|new\b|enum\b|case\b|is\b|as\b)[\w>\]]\s+" + Regex.Escape(target) + @"\s*(?:=|;|,|\)|\bin\b)")) resolved = null;
            }

            if (resolved == null) continue;
            var g = c.Groups["target"];
            edits.Add((g.Index, open - g.Index, $"{Rt}ApexEnumMethods.{(isValues ? "Values" : "ValueOf")}<{resolved}>"));
        }

        return Apply(code, edits);
    }

    // ---------- case-insensitive identifiers ----------

    private sealed class Local
    {
        public string Name, Type;
        public int At;
    }

    private static readonly Regex IdentRx = new(@"(?<![\w@.:])[A-Za-z_]\w*|(?<=\.)[A-Za-z_]\w*");
    private static readonly Regex LocalRx = new(@"(?<![\w.@])(?<type>[A-Za-z_][\w.]*(?:<[\w.<>,\s?]+>)?(?:\[\])?\??)\s+(?<name>@?[A-Za-z_]\w*)\s*(?==(?!=)|;|,|\)|:|\bin\b)");

    private static List<Local> Locals(string m, int start, int end)
    {
        var list = new List<Local>();
        foreach (Match l in LocalRx.Matches(m.Substring(start, end - start)))
        {
            var type = l.Groups["type"].Value;
            var name = l.Groups["name"].Value.TrimStart('@');
            if (Keywords.Contains(type) && type is not ("int" or "long" or "decimal" or "double" or "bool" or "string" or "object" or "var" or "char")) continue;
            if (Keywords.Contains(name)) continue;
            var at = start + l.Groups["name"].Index;
            list.Add(new Local { Name = name, Type = type, At = at });
            // Additional declarators: int a = 1, b = 2;
            var i = start + l.Index + l.Length;
            if (m[i] is '=' or ',' && SourceScanner.PrevNonSpace(m, start + l.Index - 1) is var p && (p < 0 || m[p] is not ('(' or ',')))
            {
                while (i < end && m[i] != ';' && m[i] != '}' && m[i] != ')')
                {
                    if (m[i] is '(' or '[' or '{') { var c = SourceScanner.FindClose(m, i); if (c < 0) break; i = c + 1; continue; }
                    if (m[i] == ',')
                    {
                        var more = Regex.Match(m.Substring(i + 1, Math.Min(80, end - i - 1)), @"^\s*([A-Za-z_]\w*)\s*(?=[=;,])");
                        if (more.Success) list.Add(new Local { Name = more.Groups[1].Value, Type = type, At = i + 1 + more.Groups[1].Index });
                    }

                    i++;
                }
            }
        }

        return list;
    }

    private static string FixCase(string code, Symbols symbols)
    {
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (var type in Scan(m, false).Where(t => t.Kind == "class"))
        {
            var self = symbols.Find(type.Qualified);
            foreach (var member in type.Members)
            {
                int start, end;
                if (member.Body >= 0) { start = member.IsMethod ? member.Paren : member.Body; end = member.BodyEnd; }
                else if (!member.IsMethod && member.Header.Contains('=')) { start = member.Start + member.Header.IndexOf('='); end = member.End; }
                else continue;
                FixScope(m, start, end, self, symbols, edits);
            }
        }

        return Apply(code, edits);
    }

    private static void FixScope(string m, int start, int end, TypeInfo self, Symbols symbols, List<(int, int, string)> edits)
    {
        var locals = Locals(m, start, end);
        var declared = new HashSet<int>(locals.Select(l => l.At));
        Local FindLocal(string name, int at)
        {
            Local folded = null;
            foreach (var l in locals)
            {
                if (l.At > at) break;
                if (l.Name == name) return l;
                if (string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) folded = l;
            }

            return folded;
        }

        // A nested type declared in an enclosing class hides a runtime type of the same name.
        TypeInfo Scoped(string type)
        {
            if (string.IsNullOrEmpty(type)) return null;
            for (var scope = self?.Qualified; !string.IsNullOrEmpty(scope);)
            {
                if (symbols.Types.TryGetValue(scope + "." + type, out var nested) && nested.User) return nested;
                var dot = scope.LastIndexOf('.');
                scope = dot < 0 ? null : scope.Substring(0, dot);
            }

            return symbols.Find(type);
        }

        TypeInfo ReceiverType(string recv, int at)
        {
            if (recv is "this" or "base") return self;
            if (symbols.Types.ContainsKey(recv) && !locals.Any(x => x.Name == recv && x.At <= at) && symbols.Lookup(self, recv, false) != recv) return Scoped(recv);
            var l = FindLocal(recv, at);
            if (l != null) return Scoped(l.Type);
            var f = symbols.Lookup(self, recv, false);
            if (f != null) return Scoped(symbols.FieldType(self, f));
            return Scoped(recv);
        }

        var text = m.Substring(start, end - start);
        foreach (Match id in IdentRx.Matches(text))
        {
            var at = start + id.Index;
            var name = id.Value;
            if (declared.Contains(at)) continue;
            var afterAt = SourceScanner.NextNonSpace(m, at + name.Length);
            var beforeAt = SourceScanner.PrevNonSpace(m, at - 1);
            var after = m[afterAt];
            var before = m[beforeAt];
            var call = after == '(';
            if (after == '<' && Regex.IsMatch(m.Substring(afterAt, Math.Min(200, m.Length - afterAt)), @"^<[\w.<>,\s?\[\]]+>\s*\(")) continue;
            string fix = null;

            if (before == '.')
            {
                if (Keywords.Contains(name) && name is not ("value" or "get" or "set" or "record" or "init" or "where" or "when" or "and" or "or" or "not" or "dynamic" or "global")) continue;
                var rEnd = beforeAt - 1;
                if (m[rEnd] == '?') rEnd--;
                rEnd = SourceScanner.PrevNonSpace(m, rEnd);
                var rStart = rEnd;
                while (rStart >= 0 && SourceScanner.IsIdent(m[rStart])) rStart--;
                var recv = m.Substring(rStart + 1, rEnd - rStart);
                var simple = recv.Length > 0 && m[SourceScanner.PrevNonSpace(m, rStart)] is not ('.' or ':');
                var rtype = simple ? ReceiverType(recv, at) : null;
                if (recv is "Soql" or "Sosl" or "ApexEquals" or "ApexUnbox" or "ApexCast" or "ApexLists" or "ApexEnums" or "ApexNullSafe" or "AsyncRuntime" or "SchemaCatalog") continue;
                if (!simple && recv.Length > 0) rtype = symbols.Types.TryGetValue(recv, out var nested) && char.IsUpper(recv[0]) ? nested : null;

                var known = rtype == null ? null : symbols.Lookup(rtype, name, call);
                if (known != null) fix = known;
                else if (!call && symbols.TypeNames.Exact.Contains(name)) continue;
                else if (symbols.HasRuntime && (rtype == null || !rtype.User || rtype.Bases.Count > 0 || call))
                {
                    fix = (call ? symbols.Methods : symbols.Fields).Fix(name);
                    if (fix == null && !call && rtype != null && rtype.User) fix = symbols.TypeNames.Fix(name);
                }
            }
            else
            {
                if (Keywords.Contains(name)) continue;
                if (call)
                {
                    var prevWord = PrevWord(m, beforeAt);
                    if (prevWord is "new" or "is" or "as") continue;
                    fix = symbols.Lookup(self, name, true) ?? symbols.UserMethods.Fix(name);
                }
                else
                {
                    // Leave declarations and type positions alone.
                    if (SourceScanner.IsIdent(after) && !Regex.IsMatch(m.Substring(afterAt, Math.Min(4, m.Length - afterAt)), @"^(is|as|in)\b")) continue;
                    if (after == '<' && Regex.IsMatch(m.Substring(afterAt, Math.Min(120, m.Length - afterAt)), @"^<[\w.<>,\s?]+>\s*[\w({.]")) continue;
                    if (before is '<' or ',' && after is '>' or ',' && InGeneric(m, beforeAt)) continue;
                    var prevWord = PrevWord(m, beforeAt);
                    if (prevWord is "new" or "is" or "as" or "case" or "goto" or "typeof") continue;
                    if (before == '(' && after == ')')
                    {
                        var next = m[SourceScanner.NextNonSpace(m, afterAt + 1)];
                        if (SourceScanner.IsIdent(next) || next is '(' or '\u0001') continue;
                    }

                    if (before is '{' or ',' && after == '=' && m[afterAt + 1] != '=' && InInitializer(m, start, at)) continue;

                    var l = FindLocal(name, at);
                    if (l != null && l.Name != name && (symbols.Lookup(self, name, false) == name || (after == '.' && symbols.TypeNames.Exact.Contains(name)))) continue;
                    if (l != null) fix = l.Name;
                    else
                    {
                        fix = symbols.Lookup(self, name, false);
                        if (fix != null && fix != name && symbols.TypeNames.Exact.Contains(name) && after == '.') fix = null;
                        if (fix == null && after == '.' && !symbols.TypeNames.Exact.Contains(name))
                        {
                            var t = symbols.TypeNames.Fix(name);
                            if (t != null && symbols.Types.TryGetValue(t, out var ti) && ti.User && ti.Qualified == t) fix = t;
                        }
                    }
                }
            }

            if (fix != null && fix != name) edits.Add((at, name.Length, fix));
        }
    }

    private static bool InGeneric(string m, int at)
    {
        var i = at;
        while (i > 0 && (SourceScanner.IsIdent(m[i]) || m[i] is ',' or ' ' or '.' or '>' or '?' or '<'))
        {
            if (m[i] == '<' && SourceScanner.IsIdent(m[i - 1])) return true;
            i--;
        }

        return false;
    }

    private static string PrevWord(string m, int end)
    {
        var i = end;
        while (i >= 0 && SourceScanner.IsIdent(m[i])) i--;
        return m.Substring(i + 1, end - i);
    }
}
