using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide5ACompat
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    private const string Rt = "global::Apex.System.";

    private static readonly HashSet<string> NotCalls = new(StringComparer.OrdinalIgnoreCase)
    {
        "if", "for", "while", "switch", "catch", "return", "new", "and", "or", "not", "in", "else", "when", "throw", "on",
        "insert", "update", "upsert", "delete", "undelete", "merge", "instanceof", "includes", "excludes", "like", "where",
        "select", "from", "by", "having", "limit", "offset", "with", "using", "is", "as", "class", "extends", "implements",
        "sharing", "class", "trigger", "typeof", "then", "end", "to", "above", "below", "at", "find", "returning"
    };

    public static string Preprocess(string apex, string ns)
    {
        if (ns == "Moxygen" || string.IsNullOrEmpty(apex)) return apex;
        var edits = new List<(int, int, string)>();
        string m = null;
        string M() => m ??= SourceScanner.Mask(apex, false);

        // `public static @IsTest void` puts the annotation after the modifiers.
        if (apex.Contains('@'))
            foreach (Match x in Regex.Matches(M(), @"(?<![\w@])((?:(?:public|private|protected|global|static|virtual|override|webservice)\s+)+)((?:@\w+(?:\s*\([^()]*\))?\s*)+)", I))
                edits.Add((x.Index, x.Length, apex.Substring(x.Groups[2].Index, x.Groups[2].Length).Trim() + " " + x.Groups[1].Value));

        // System.Label.get(namespace, name[, language]) and Label.translationExists(...).
        if (apex.Contains("label", StringComparison.OrdinalIgnoreCase))
            foreach (Match x in Regex.Matches(M(), @"(?<![\w.])(?:System\s*\.\s*)?Label\s*\.\s*(get|translationExists)\s*(?=\()", I))
                if (!Wide9CCompat.IsUserLabel(M(), x)) edits.Add((x.Index, x.Length, "Wide5ALabels." + (x.Groups[1].Value.Equals("get", StringComparison.OrdinalIgnoreCase) ? "get" : "translationExists")));

        // Whitespace between a method name and its arguments.
        if (Regex.IsMatch(apex, @"\w[ \t]+\("))
            foreach (Match x in Regex.Matches(M(), @"(?<![\w@$])([A-Za-z_]\w*)([ \t]+)(?=\()"))
            {
                var name = x.Groups[1].Value;
                var b = SourceScanner.PrevNonSpace(m, x.Index - 1);
                var member = b >= 0 && m[b] == '.';
                if (!member && NotCalls.Contains(name)) continue;
                if (member && name.Equals("new", StringComparison.OrdinalIgnoreCase)) continue;
                edits.Add((x.Groups[2].Index, x.Groups[2].Length, ""));
            }

        if (edits.Count > 0) { apex = SourceScanner.Apply(apex, edits.OrderBy(e => e.Item1).ToList()); m = null; edits.Clear(); }
        return ShadowedTypeNames(apex);
    }

    // A local named like its type, such as `HttpRequest httpRequest`, hides that type
    // whatever the casing of later uses.
    private static string ShadowedTypeNames(string apex)
    {
        if (!Regex.IsMatch(apex, @"\b(?:HttpRequest|HttpResponse|Http)\s+h")) return apex;
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match d in Regex.Matches(m, @"(?<![\w.])(HttpRequest|HttpResponse|Http)\s+([a-z]\w*)\s*(?=[=;,)])"))
        {
            string type = d.Groups[1].Value, name = d.Groups[2].Value;
            if (!type.Equals(name, StringComparison.OrdinalIgnoreCase) || !apex.Contains(type + ".", StringComparison.Ordinal) && !Regex.IsMatch(apex, @"\b" + type + @"\s*\.")) continue;
            var end = ScopeEnd(m, d.Index + d.Length);
            foreach (Match u in Regex.Matches(m.Substring(d.Index + d.Length, end - d.Index - d.Length), @"(?<![\w.@])" + Regex.Escape(name) + @"(?=\s*\.\s*((?:get|set|send)\w*)\s*\()", I))
            {
                if (u.Value == name || u.Groups[1].Value is "class" or "SObjectType" or "sObjectType") continue;
                edits.Add((d.Index + d.Length + u.Index, u.Length, name));
            }
        }
        return edits.Count == 0 ? apex : SourceScanner.Apply(apex, edits.Distinct().OrderBy(e => e.Item1).ToList());
    }

    private static int ScopeEnd(string m, int at)
    {
        var depth = 0;
        for (var i = at; i < m.Length; i++)
        {
            var c = m[i];
            if (c == '(') depth++;
            else if (c == ')' && --depth < 0)
            {
                // A parameter's scope is the body that follows.
                var open = SourceScanner.NextNonSpace(m, i + 1);
                if (open < m.Length && m[open] == '{') { var close = SourceScanner.FindClose(m, open); return close < 0 ? m.Length : close; }
                return i;
            }
            else if (c == '{') { var close = SourceScanner.FindClose(m, i); if (close < 0) return m.Length; i = close; }
            else if (c == '}') return i;
        }
        return m.Length;
    }

    // ---------- methods renamed because they share a name with a field ----------

    private static readonly Lazy<(HashSet<string> Methods, HashSet<string> Types)> Runtime = new(() =>
    {
        var methods = new HashSet<string>(StringComparer.Ordinal);
        var types = new HashSet<string>(StringComparer.Ordinal);
        var asm = typeof(Wide5ACompat).Assembly;
        foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith("RtSrc.") && !n.Contains("ApexBoxing") && !n.Contains("GeneratedObjects")))
        {
            using var reader = new StreamReader(asm.GetManifestResourceStream(res));
            var text = reader.ReadToEnd();
            foreach (Match x in Regex.Matches(text, @"\bpublic\s+(?:(?:static|virtual|override|new|abstract)\s+)*[\w.<>?,\[\]]+\s+([a-z]\w*)\s*(?:<[^>()]*>)?\(")) methods.Add(x.Groups[1].Value);
            foreach (Match x in Regex.Matches(text, @"(?m)^public\s+(?:(?:static|sealed|abstract|partial)\s+)*class\s+(\w+)")) types.Add(x.Groups[1].Value);
        }
        return (methods, types);
    });

    internal sealed class Collisions
    {
        public readonly Dictionary<string, HashSet<int>> Arities = new(StringComparer.Ordinal);
        public readonly HashSet<string> UserTypes = new(StringComparer.Ordinal);
    }

    private static int Arity(string masked, int open)
    {
        var close = SourceScanner.FindClose(masked, open);
        if (close < 0) return -1;
        var inner = masked.Substring(open + 1, close - open - 1);
        return string.IsNullOrWhiteSpace(inner) ? 0 : SourceScanner.SplitArgs(inner, true).Count;
    }

    public static Collisions Scan(IEnumerable<string> codes, IEnumerable<string> names)
    {
        var result = new Collisions();
        var wanted = names.Where(n => Runtime.Value.Methods.Contains(n)).ToList();
        if (wanted.Count == 0) return result;
        var decl = new Regex(@"(?m)^[ \t]*(?:\[[^\]]*\]\s*)*(?:(?:public|private|protected|internal|static|virtual|override|abstract|new|sealed)\s+)*(?!return\b|new\b|else\b)[\w.<>?,\[\]: ]+?\s+(" + string.Join("|", wanted.Select(Regex.Escape)) + @")\s*\(");
        foreach (var code in codes)
        {
            foreach (Match t in Regex.Matches(code, @"\b(?:class|interface|enum)\s+(\w+)")) result.UserTypes.Add(t.Groups[1].Value);
            if (!wanted.Any(n => code.Contains(n, StringComparison.Ordinal))) continue;
            var m = SourceScanner.Mask(code, true);
            foreach (Match d in decl.Matches(m))
            {
                var open = d.Index + d.Length - 1;
                var close = SourceScanner.FindClose(m, open);
                if (close < 0) continue;
                var next = SourceScanner.NextNonSpace(m, close + 1);
                if (next >= m.Length || m[next] is not ('{' or ';')) continue;
                var name = d.Groups[1].Value;
                if (!result.Arities.TryGetValue(name, out var set)) result.Arities[name] = set = new();
                set.Add(Arity(m, open));
            }
        }
        return result;
    }

    // Calls that reach a runtime method keep their name when a user method of the same name is renamed.
    public static bool KeepsRuntimeName(Collisions c, string name, string code, int at, int open)
    {
        if (c == null || !c.Arities.TryGetValue(name, out var arities) || at == 0 || code[at - 1] != '.') return false;
        var s = at - 1;
        while (s > 0 && SourceScanner.IsIdent(code[s - 1])) s--;
        var recv = code.Substring(s, at - 1 - s);
        if (recv is "this" or "base") return false;
        if (recv.Length > 0 && char.IsUpper(recv[0]) && (s == 0 || code[s - 1] != '.') && !c.UserTypes.Contains(recv) && Runtime.Value.Types.Contains(recv)) return true;
        var arity = Arity(SourceScanner.Mask(code.Substring(open, Math.Min(code.Length - open, 4000)), true), 0);
        return arity >= 0 && !arities.Contains(arity);
    }

    // ---------- generated code repairs ----------

    private static readonly Regex StartDecl = new(@"\bobject\s+start\s*\(\s*(?:(?:global::)?Apex\.System\.)?Database\.BatchableContext\b");
    private static readonly Regex StartUse = new(@"(?<type>(?:List<[\w.]+>|Database\.QueryLocator|Iterable<[\w.]+>))\s+@?\w+\s*=\s*(?<call>(?:new\s+[\w.]+\([^;()]*\)|@?\w+(?:\.\w+)?)\s*\.\s*start\s*\([^;]*\))\s*;");
    private static readonly Regex MapInit = new(@"\bnew\s+Map<");
    private const string Gen = @"(?:[^<>()]|<(?<d>)|>(?<-d>))*(?(d)(?!))";

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        var files = results.Where(r => r.Success && r.OutputPath != null).Select(r => r.OutputPath).Distinct().Where(File.Exists).ToDictionary(f => f, File.ReadAllText);
        var batch = files.Values.Any(c => StartDecl.IsMatch(c));
        foreach (var (file, code) in files)
        {
            var updated = code;
            if (updated.Contains('\'')) updated = QuoteLeftovers(updated);
            if (batch && updated.Contains("start"))
                updated = StartUse.Replace(updated, x =>
                {
                    var call = x.Groups["call"].Value;
                    var sm = Regex.Match(call, @"\.\s*start\s*\(");
                    var open = sm.Index + sm.Length - 1;
                    if (SourceScanner.FindClose(SourceScanner.Mask(call, true), open) != call.Length - 1) return x.Value;
                    return x.Value.Substring(0, x.Groups["call"].Index - x.Index) + Rt + "ApexCovariance.Cast<" + x.Groups["type"].Value + ">(" + call + ");";
                });
            if (updated.Contains("new Map<")) updated = MapValues(updated);
            if (updated.Contains("List<object> ") && updated.Contains("Database.")) updated = DmlResultsAsObjects(updated);
            if (updated.Contains("try")) updated = InspectedCasts(updated);
            if (updated.Contains("Comparator<")) updated = ObjectComparators(updated);
            if (updated != code) File.WriteAllText(file, updated);
        }
    }

    // The upstream generator leaves Apex string literals inside index expressions untouched.
    private static string QuoteLeftovers(string code)
    {
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        var i = m.IndexOf('\'');
        while (i >= 0)
        {
            var x = Regex.Match(m.Substring(i, Math.Min(m.Length - i, 2000)), @"^'(?:\\.|[^'\\\n])*'");
            if (!x.Success) { i = m.IndexOf('\'', i + 1); continue; }
            var body = code.Substring(i + 1, x.Length - 2);
            var single = Regex.IsMatch(body, @"^\\u[0-9a-fA-F]{4}$") || body == "\\0";
            if (!single && InIndex(m, i))
            {
                var text = Regex.Replace(body, @"\\'|""", e => e.Value == "\"" ? "\\\"" : "'");
                edits.Add((i, x.Length, "\"" + text + "\""));
            }
            i = m.IndexOf('\'', i + x.Length);
        }
        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits);
    }

    private static bool InIndex(string m, int at)
    {
        var depth = 0;
        for (var i = at - 1; i >= 0; i--)
        {
            var c = m[i];
            if (c is ')' or ']') depth++;
            else if (c == '(') depth = Math.Max(0, depth - 1);
            else if (c == '[') { if (depth-- == 0) { var b = SourceScanner.PrevNonSpace(m, i - 1); return b >= 0 && (SourceScanner.IsIdent(m[b]) || m[b] is ')' or ']'); } }
            else if (c is ';' or '{' or '}') return false;
        }
        return false;
    }

    // `new Map<K, List<Base>>{k => new List<Derived>()}` upcasts each value.
    private static string MapValues(string code)
    {
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match x in MapInit.Matches(m))
        {
            var g = x.Index + x.Length - 1;
            var close = GenericClose(m, g);
            if (close < 0) continue;
            var args = SourceScanner.SplitArgs(m.Substring(g + 1, close - g - 1), true);
            if (args.Count != 2 || !Regex.IsMatch(args[1], @"^(?:List|Map)<")) continue;
            var open = SourceScanner.NextNonSpace(m, close + 1);
            if (open >= m.Length || m[open] != '{') continue;
            var end = SourceScanner.FindClose(m, open);
            if (end < 0) continue;
            var want = Regex.Replace(args[1], @"\s", "");
            for (var i = open + 1; i < end; i++)
            {
                if (m[i] != '{') continue;
                var stop = SourceScanner.FindClose(m, i);
                if (stop < 0) break;
                var parts = SourceScanner.SplitArgs(code.Substring(i + 1, stop - i - 1), true);
                if (parts.Count == 2 && Regex.Match(parts[1], @"^new\s+((?:List|Map)<" + Gen + @">)\s*[({]") is { Success: true } v && Regex.Replace(v.Groups[1].Value, @"\s", "") != want)
                {
                    var at = code.IndexOf(parts[1], i + 1 + parts[0].Length, StringComparison.Ordinal);
                    if (at > 0) { edits.Add((at, 0, Rt + "ApexCovariance.Up<" + want + ">(")); edits.Add((at + parts[1].Length, 0, ")")); }
                }
                i = stop;
            }
        }
        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits.OrderBy(e => e.Item1).ToList());
    }

    // Apex lets a Comparator<X> be cast to Comparator<Object>.
    private static string ObjectComparators(string code)
    {
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match x in Regex.Matches(m, @"\bclass\s+\w+\s*:[^{;]*?\bComparator<(?<t>[\w.]+)>"))
        {
            var t = x.Groups["t"].Value;
            if (t == "object") continue;
            var open = m.IndexOf('{', x.Index);
            var close = SourceScanner.FindClose(m, open);
            if (open < 0 || close < 0) continue;
            var body = m.Substring(open, close - open);
            if (m.Substring(x.Index, open - x.Index).Contains("Comparator<object>") || !Regex.IsMatch(body, @"\bcompare\s*\(")) continue;
            edits.Add((x.Index + x.Length, 0, ", Comparator<object>"));
            edits.Add((open + 1, 0, $" int Comparator<object>.compare(object a, object b) => ((Comparator<{t}>)this).compare({Rt}Wide5AObject.Arg<{t}>(a), {Rt}Wide5AObject.Arg<{t}>(b)); "));
        }
        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits);
    }

    private static string InspectedCasts(string code)
    {
        if (!Regex.IsMatch(code, @"\([A-Z][\w.]*\)\s*\w+\s*;")) return code;
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match x in Regex.Matches(m, @"\btry\s*\{"))
        {
            var open = x.Index + x.Length - 1;
            var close = SourceScanner.FindClose(m, open);
            if (close < 0 || close - open > 200) continue;
            var c = Regex.Match(m.Substring(open, close - open), @"(?<==\s*)\((?<t>[A-Z]\w*(?:\.[A-Z]\w*)*)\)\s*(?<v>@?\w+)\s*;");
            if (!c.Success) continue;
            var v = c.Groups["v"].Value;
            var t = c.Groups["t"].Value;
            if (t is "ID" or "Date" or "Datetime" or "Time" or "AggregateResult" || t.StartsWith("Apex")) continue;
            var decl = Regex.Matches(m.Substring(Math.Max(0, open - 1500), Math.Min(1500, open)), @"(?<![\w.])([\w.<>\]?]+)\s+" + Regex.Escape(v) + @"\s*[=;,)]").LastOrDefault();
            if (decl == null || decl.Groups[1].Value != "object") continue;
            edits.Add((open + c.Index, c.Length, Rt + "Wide5AObject.Down<" + t + ">(" + v + ");"));
        }
        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits);
    }

    // `return Database.insert(records, opts, level);` from a method declared List<Object>.
    private static string DmlResultsAsObjects(string code)
    {
        var m = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match x in Regex.Matches(m, @"\bList<object>\s+\w+\s*\([^)]*\)\s*\{"))
        {
            var open = x.Index + x.Length - 1;
            var close = SourceScanner.FindClose(m, open);
            if (close < 0) continue;
            foreach (Match ret in Regex.Matches(m.Substring(open, close - open), @"\breturn\s+([^;{}]+);"))
            {
                var expr = ret.Groups[1].Value.TrimEnd();
                var call = Regex.Match(expr, @"(?:^|[?:]\s*)Database\.(?:insert|update|upsert|delete|undelete|merge|convertLead)\s*\(");
                if (!call.Success || !expr.EndsWith(')') || Regex.IsMatch(expr, @"^\s*global::Apex\.System\.ApexCovariance\.Up<[^>]*(?:>)?>\(") && !expr.Contains('?')) continue;
                var at = open + ret.Groups[1].Index;
                edits.Add((at, 0, Rt + "ApexCovariance.Up<List<object>>("));
                edits.Add((at + expr.Length, 0, ")"));
            }
        }
        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits);
    }

    private static int GenericClose(string m, int open)
    {
        var depth = 0;
        for (var i = open; i < m.Length; i++)
        {
            if (m[i] == '<') depth++;
            else if (m[i] == '>' && --depth == 0) return i;
            else if (m[i] is ';' or '{' or '(') return -1;
        }
        return -1;
    }

    public static string LabelRegistration(IEnumerable<KeyValuePair<string, string>> labels, string more = "")
    {
        var sb = new StringBuilder("internal static class MoxygenLabelRegistration\n{\n    [global::System.Runtime.CompilerServices.ModuleInitializer]\n    internal static void Register()\n    {\n");
        foreach (var l in labels) sb.Append("        Wide5ALabels.Register(").Append(DescribeMetadataSupport.Literal(l.Key)).Append(", ").Append(DescribeMetadataSupport.Literal(l.Value ?? "")).Append(");\n");
        return sb.Append(more).Append("    }\n}\n").ToString();
    }
}

internal static partial class ClassStructureSupport
{
    // Every Apex object inherits toString, equals and hashCode, so a class satisfies
    // interface methods with those signatures without declaring them.
    private static void InheritObjectMethods(World w)
    {
        foreach (var t in w.All.Where(t => t.Kind == "class" && t.Bases.Count > 0))
        {
            var chain = w.Chain(t);
            var top = chain[^1];
            if (top.Bases.Count > 0 && w.Find(top.Bases[0], top.Outer ?? top) is var first && (first == null || first.Runtime && first.Kind != "interface")) continue;
            var impls = chain.SelectMany(Methods).ToList();
            var inherited = chain.Count > 1 ? w.Interfaces(chain[1], false) : new List<TypeDecl>();
            var sb = new StringBuilder();
            foreach (var iface in w.Interfaces(t, true))
            {
                if (iface.Runtime || inherited.Contains(iface)) continue;
                foreach (var req in Methods(iface))
                {
                    if (req.Has("static") || req.Body >= 0 || impls.Any(x => x.Name == req.Name && x.Params.Count == req.Params.Count)) continue;
                    var call = (req.Name, req.Params.Count) switch
                    {
                        ("toString", 0) when req.Type == "string" => Rt + "Wide5AObject.Text(this)",
                        ("hashCode", 0) => Rt + "StdlibEnumExtensions.hashCode(this)",
                        ("equals", 1) when req.Params[0].Type == "object" => Rt + "StdlibEnumExtensions.equals(this, __a0)",
                        _ => null
                    };
                    if (call == null) continue;
                    // An abstract class whose subclasses implement the method keeps the abstract declaration.
                    if (Regex.IsMatch(t.Header, @"\babstract\b") && w.All.Any(d => d != t && d.Kind == "class" && w.Chain(d).Contains(t) && Methods(d).Any(x => x.Name == req.Name && x.Params.Count == req.Params.Count))) continue;
                    sb.Append($"\n{req.Type} {iface.Qualified}.{req.Name}({(req.Params.Count == 1 ? "object __a0" : "")}) {{ return {call}; }}");
                }
            }
            if (sb.Length > 0) t.File.Edits.Add((t.Close, 0, sb.Append('\n').ToString()));
        }
    }
}

internal static partial class CovarianceSupport
{
    // A subclass of another class's inner class sees the static fields of that outer class.
    private static void QualifyInheritedOuterStatics(World w)
    {
        var done = new HashSet<(Src, int)>();
        foreach (var t in w.All.Where(t => t.Kind == "class" && t.Bases.Count > 0))
        {
            var chain = w.Chain(t);
            var inherited = new Dictionary<string, TypeDecl>();
            foreach (var b in chain.Skip(1))
                for (var o = b.Outer; o != null; o = o.Outer)
                    if (o.Root != t.Root && !o.Runtime)
                        foreach (var f in o.Members)
                            if (!f.IsMethod && f.Name != null && f.Has("static") && f.Access is "public" or "protected" or "internal"
                                && !chain.Any(c => c.Members.Any(x => x.Name == f.Name)) && !t.Root.Members.Any(x => x.Name == f.Name) && w.Find(f.Name, t) == null)
                                inherited.TryAdd(f.Name, o);
            if (inherited.Count == 0) continue;
            var m = t.File.Mask;
            foreach (var mem in t.Members)
            {
                var from = mem.IsCtor ? mem.ParenEnd : mem.Body >= 0 ? mem.Body : mem.Start;
                var to = mem.Last;
                if (from < 0 || to <= from) continue;
                var body = m.Substring(from, to - from);
                var locals = new HashSet<string>(mem.Params.Select(q => q.Name));
                if (mem.Body >= 0) foreach (var l in BodyLocals(m, mem)) locals.Add(l.Name);
                foreach (Match x in Regex.Matches(body, @"(?<![\w.@:])[A-Za-z_]\w*"))
                {
                    if (!inherited.TryGetValue(x.Value, out var o) || locals.Contains(x.Value)) continue;
                    var at = from + x.Index;
                    var b = At(m, Prev(m, at - 1));
                    var a = At(m, Next(m, at + x.Length));
                    if (b == '.' || a is '(' or '<' or '>') continue;
                    if (Id(b) && WordBefore(m, at) is not ("return" or "in" or "else" or "case" or "throw")) continue;
                    if (mem.Body >= 0 && at > mem.Body && IsNamedArg(m, mem.Body, at, x.Length)) continue;
                    if (done.Add((t.File, at))) t.File.Edits.Add((at, 0, o.Qualified + "."));
                }
            }
        }
    }
}
