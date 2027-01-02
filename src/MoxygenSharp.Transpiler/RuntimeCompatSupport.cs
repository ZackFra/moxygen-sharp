using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Apex object string conversion, null checks on map lookups, and ApexClass source for user code.
internal static class RuntimeCompatSupport
{
    private const string Rt = "global::Apex.System.";
    private static readonly Regex ClassDecl = new(@"(?<![\w.@])(?<mods>(?:\b(?:public|private|protected|internal|abstract|sealed|static|partial|new)\s+)*)class\s+@?(?<name>\w+)\s*(?:<[^>{]*>)?\s*(?::\s*(?<bases>[^{]+?))?\s*\{", RegexOptions.Compiled);
    private static readonly Regex ToStringDecl = new(@"(?<![\w.])(?<mods>(?:(?:public|protected|internal|private|virtual|new|override|abstract)\s+)+)string\s+toString\s*\(\s*\)\s*(?=[{;]|=>)", RegexOptions.Compiled);
    private static readonly Regex Lookup = new(@"(?<=[;{}]\s*)\b(?<type>bool|int|long|decimal|double)\s+(?<name>@?\w+)\s*=\s*(?<map>(?:this\.)?@?\w+(?:\.@?\w+)*)\.get\(", RegexOptions.Compiled);
    private static readonly Regex ValueOf = new(@"(?<![\w.:])(?:(?:global::)?Apex\.System\.)?String\.valueOf(?=\s*\()", RegexOptions.Compiled);
    private static readonly Regex TriggerType = new(@"(?<![\w.])(Trigger\.(?:@new|old)\s*\[[^\[\]]*\])\s*\.getSObjectType\s*\(", RegexOptions.Compiled);
    private static readonly Regex Receiver = new(@"(?<![\w.@)\]?])(?<!:{2})(?<!\bglobal:)(?<!(?<![\w)\]\u0001]):)(?<!new\s)(?!base\b|true\b|false\b)((?:@?[A-Za-z_]\w*)(?:\s*\[[^\[\]()]*\])*(?:\.@?[A-Za-z_]\w*(?:\s*\[[^\[\]()]*\])*)*)\.ToString\(\)", RegexOptions.Compiled);
    private static readonly Regex DoubleGet = new(@"\(double\)\s*@?\w+(?:\[[^\[\]]*\]|\.@?\w+)*\.get\(", RegexOptions.Compiled);
    private static readonly Regex BodyText = new(@"(?<![\w.@)\]?])((?:@?\w+\.)*requestBody)\s*\.toString\s*\(\s*\)", RegexOptions.Compiled);
    private static readonly Regex EnumDecl = new(@"\benum\s+@?(\w+)", RegexOptions.Compiled);
    private static readonly Regex FieldDecl = new(@"(?m)^[ \t]*(?:\[[^\]\n]*\][ \t]*)*(?:(?:public|private|protected|internal|static)\s+)+(?<type>(?:\w+\.)*(?<simple>\w+))\s+(?<name>@?\w+)\s*(?:=\s*(?:default|null)\s*)?;", RegexOptions.Compiled);
    private static readonly Regex ChildLoop = new(@"\bforeach\s*\(", RegexOptions.Compiled);

    private sealed class Decl
    {
        public string File, Name, Base;
        public int Open, Close;
        public bool Skip, Declares, Abstract;
    }

    private static string Simple(string type)
    {
        type = type.Trim();
        var generic = type.IndexOf('<');
        if (generic >= 0) type = type.Substring(0, generic);
        return type.Substring(type.LastIndexOf('.') + 1).TrimStart('@');
    }

    public static void Postprocess(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        var files = new Dictionary<string, (string Code, string Masked)>();
        var decls = new List<Decl>();
        foreach (var r in results.Where(r => r.Success && File.Exists(r.OutputPath)))
        {
            var code = File.ReadAllText(r.OutputPath);
            var masked = SourceScanner.Mask(code, true);
            files[r.OutputPath] = (code, masked);
            foreach (Match m in ClassDecl.Matches(masked))
            {
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var mods = m.Groups["mods"].Value;
                var bases = m.Groups["bases"].Success ? SourceScanner.SplitArgs(m.Groups["bases"].Value, true) : new List<string>();
                decls.Add(new Decl
                {
                    File = r.OutputPath, Name = m.Groups["name"].Value, Open = open, Close = close,
                    Base = bases.Count > 0 ? Simple(bases[0]) : null,
                    Skip = Regex.IsMatch(mods, @"\b(static|partial)\b"),
                });
            }
        }

        var byName = new Dictionary<string, Decl>();
        foreach (var d in decls) byName.TryAdd(d.Name, d);
        Decl Owner(string file, int at) => decls.Where(d => d.File == file && d.Open < at && at < d.Close).OrderByDescending(d => d.Open).FirstOrDefault();
        Decl Parent(Decl d) => d.Base != null && byName.TryGetValue(d.Base, out var p) && p != d ? p : null;
        IEnumerable<Decl> Ancestors(Decl d)
        {
            var depth = 0;
            for (var p = Parent(d); p != null && depth++ < 32; p = Parent(p)) yield return p;
        }

        var methods = new List<(Decl Owner, Match Match)>();
        foreach (var (file, (_, masked)) in files)
        {
            foreach (Match m in ToStringDecl.Matches(masked))
            {
                var owner = Owner(file, m.Index);
                if (owner == null) continue;
                owner.Declares = true;
                owner.Abstract = m.Groups["mods"].Value.Contains("abstract");
                methods.Add((owner, m));
            }
        }

        var enums = new HashSet<string>(files.Values.SelectMany(f => EnumDecl.Matches(f.Masked).Select(m => m.Groups[1].Value)));
        foreach (var (file, (code, masked)) in files)
        {
            var edits = new List<(int, int, string)>();
            foreach (Match m in BodyText.Matches(masked))
                edits.Add((m.Index, m.Length, Rt + "RecipesCompat.BodyText(" + m.Groups[1].Value + ")"));
            if (enums.Count > 0) NullableEnumFields(masked, enums, edits);
            foreach (var (owner, m) in methods.Where(x => x.Owner.File == file))
            {
                var g = m.Groups["mods"];
                var access = string.Join(" ", g.Value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Where(w => w is "public" or "protected" or "internal" or "private"));
                string mods;
                if (Ancestors(owner).Any(a => a.Declares)) mods = access + " override ";
                else if (owner.Abstract) continue;
                else if (decls.Any(d => d.Declares && Ancestors(d).Contains(owner))) mods = access + " virtual ";
                else continue;
                edits.Add((g.Index, g.Length, mods));
            }

            foreach (var d in decls.Where(d => d.File == file && !d.Skip))
            {
                // Exceptions and runtime base classes keep their own representation.
                var root = Ancestors(d).LastOrDefault() ?? d;
                if (root.Base != null && (root.Base.EndsWith("Exception") || root.Base is "SObject")) continue;
                if (Parent(d) is { Skip: false }) continue;
                edits.Add((d.Open + 1, 0, " public override string ToString() => " + Rt + "ApexText.Format(this);"));
            }

            if (!byName.ContainsKey("String"))
                foreach (Match m in ValueOf.Matches(masked))
                    edits.Add((m.Index, m.Length, Rt + "ApexText.ValueOf"));

            foreach (Match m in Regex.Matches(masked, @"(?<![\w.@])(true|false)\.ToString\(\)"))
                edits.Add((m.Index, m.Length, "\"" + m.Groups[1].Value + "\""));

            // The upstream converter turns String.valueOf(x) into x.ToString().
            foreach (Match m in Receiver.Matches(masked))
                edits.Add((m.Index, m.Length, Rt + "ApexText.ValueOf(" + code.Substring(m.Groups[1].Index, m.Groups[1].Length) + ")"));

            foreach (Match m in DoubleGet.Matches(masked))
            {
                var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
                if (close < 0) continue;
                var next = SourceScanner.NextNonSpace(masked, close + 1);
                if (next < masked.Length && masked[next] is '.' or '[') continue;
                edits.Add((m.Index, "(double)".Length, Rt + "ApexText.ToDouble("));
                edits.Add((close + 1, 0, ")"));
            }

            // Trigger.new is dynamic, and the dynamic binder finds the static getSObjectType.
            foreach (Match m in TriggerType.Matches(masked))
                edits.Add((m.Index, m.Groups[1].Length, "((SObject)" + m.Groups[1].Value + ")"));

            foreach (Match m in ChildLoop.Matches(masked))
            {
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var header = masked.Substring(open + 1, close - open - 1);
                var call = Regex.Match(header, @"\bin\s+(?<src>.*\.(?:getSObjects|UserSObjects)\s*\()[^()]*\)\s*$", RegexOptions.Singleline);
                if (!call.Success) continue;
                var start = open + 1 + call.Groups["src"].Index;
                edits.Add((start, 0, Rt + "ApexText.Children("));
                edits.Add((close, 0, ")"));
            }

            foreach (Match m in Regex.Matches(masked, @"(?<![\w.@)\]])((?:this\.)?@?[A-Za-z_]\w*(?:\.@?[A-Za-z_]\w*)*)\s+is\s+Iterable<object>(?![\w.])"))
                edits.Add((m.Index, m.Length, Rt + "ApexIterable.Is(" + m.Groups[1].Value + ")"));
            foreach (Match m in Regex.Matches(masked, @"\(Iterable<object>\)\s*((?:this\.)?@?[A-Za-z_]\w*(?:\.@?[A-Za-z_]\w*)*)(?=\s*[;,)])"))
                edits.Add((m.Index, m.Length, Rt + "ApexIterable.Of(" + m.Groups[1].Value + ")"));

            foreach (Match m in Regex.Matches(masked, "(?<=\\u0001)\\s*\\+\\s*(@?[A-Za-z_]\\w*)(?=\\s*[;)+])"))
            {
                var name = m.Groups[1];
                if (code[m.Index - 1] != '"') continue;
                var declared = Regex.Matches(masked.Substring(0, m.Index), @"(?<![\w.<>])([A-Za-z_][\w.<>?,]*)\s+" + Regex.Escape(name.Value) + @"\s*[=;,)]").LastOrDefault();
                if (declared?.Groups[1].Value != "object") continue;
                edits.Add((name.Index, name.Length, Rt + "ApexIterable.Concat(" + name.Value + ")"));
            }

            // A List<SObject> built in Apex has no SObjectType.
            foreach (Match m in Regex.Matches(masked, @"\bnew\s+List<SObject>\s*(?=[({])"))
            {
                var end = SourceScanner.FindClose(masked, m.Index + m.Length);
                if (end < 0) continue;
                var next = SourceScanner.NextNonSpace(masked, end + 1);
                if (next < masked.Length && masked[next] == '{') end = SourceScanner.FindClose(masked, next);
                if (end < 0) continue;
                edits.Add((m.Index, 0, Rt + "GenericRows.Of("));
                edits.Insert(0, (end + 1, 0, ")"));
            }

            // An Id held as Object can be cast to String.
            foreach (Match m in Regex.Matches(masked, @"(?<![\w)\]])\(string\)\s*(?=(?:this\.)?@?\w+(?:\.@?\w+)*\.get\()"))
            {
                var start = m.Index + m.Length;
                var end = SourceScanner.FindClose(masked, masked.IndexOf('(', start));
                if (end < 0) continue;
                var next = SourceScanner.NextNonSpace(masked, end + 1);
                if (next < masked.Length && masked[next] is '.' or '[' or '?' or '(') continue;
                edits.Add((m.Index, m.Length, Rt + "GenericRows.Text("));
                edits.Insert(0, (end + 1, 0, ")"));
            }

            // Integer.valueOf(Object) returns null for null.
            foreach (Match m in Regex.Matches(masked, @"(?<![=!<>])=\s*(?<call>Integer\.valueOf)\("))
            {
                var end = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
                if (end < 0) continue;
                var next = SourceScanner.NextNonSpace(masked, end + 1);
                if (next >= masked.Length || masked[next] != ';') continue;
                var call = m.Groups["call"];
                edits.Add((call.Index, call.Length, Rt + "GenericRows.Int"));
            }

            // An Id is also an instance of String.
            if (!Regex.IsMatch(masked, @"\bis\s+ID\b"))
                foreach (Match m in Regex.Matches(masked, @"(?<=[\w)\]]\s+is\s+)string\b(?!\s*(?:[\[?@A-Za-z_]))"))
                    edits.Add((m.Index, m.Length, "(string or " + Rt + "ID)"));

            NullLookups(code, masked, edits);
            if (edits.Count > 0) File.WriteAllText(file, Apply(code, edits));
        }
    }

    // Unassigned enum fields that are compared with null start out null.
    private static void NullableEnumFields(string masked, HashSet<string> enums, List<(int, int, string)> edits)
    {
        if (!masked.Contains("null")) return;
        foreach (Match m in FieldDecl.Matches(masked))
        {
            if (!enums.Contains(m.Groups["simple"].Value)) continue;
            var name = Regex.Escape(m.Groups["name"].Value);
            var use = @"(?<![\w.@])(?:this\.)?" + name;
            if (!Regex.IsMatch(masked, @"ApexStdlib\.(?:Eq|Neq)\(\s*" + use + @"\s*,\s*null\s*\)|" + use + @"\s*[!=]=\s*null\b")) continue;
            var safe = true;
            var local = new List<(int, int, string)> { (m.Groups["type"].Index + m.Groups["type"].Length, 0, "?") };
            foreach (Match u in Regex.Matches(masked, use + @"(?!\w)"))
            {
                if (u.Index == m.Groups["name"].Index) continue;
                var from = SourceScanner.PrevNonSpace(masked, u.Index - 1) + 1;
                var before = masked.Substring(Math.Max(0, from - 24), Math.Min(24, from));
                var after = masked.Substring(u.Index + u.Length, Math.Min(12, masked.Length - u.Index - u.Length));
                if (Regex.IsMatch(before, @"ApexStdlib\.(?:Eq|Neq)\(\s*$") && Regex.IsMatch(after, @"^\s*,\s*null")) continue;
                if (Regex.IsMatch(after, @"^\s*[!=]=\s*null")) continue;
                if (before.EndsWith("ApexBoxing.Switch(") && after.StartsWith(")")) continue;
                if (Regex.IsMatch(before, @"[;{}:]\s*$") && Regex.IsMatch(after, @"^\s*=(?!=)")) continue;
                if (Regex.IsMatch(after, @"^\s*\.")) { local.Add((u.Index, u.Length, u.Value + ".Value")); continue; }
                safe = false;
                break;
            }
            if (safe) edits.AddRange(local);
        }
    }

    private static string Apply(string text, List<(int, int, string)> edits)
    {
        var sb = new StringBuilder(text.Length + 128);
        var at = 0;
        foreach (var e in edits.Select((e, i) => (e, i)).OrderBy(x => x.e.Item1).ThenBy(x => x.e.Item2).ThenBy(x => x.i).Select(x => x.e))
        {
            if (e.Item1 < at) continue;
            sb.Append(text, at, e.Item1 - at).Append(e.Item3);
            at = e.Item1 + e.Item2;
        }
        return sb.Append(text, at, text.Length - at).ToString();
    }

    // `Boolean b = map.get(k); if (b == null)`: the C# local cannot hold null,
    // so a companion flag records whether the lookup missed.
    private static void NullLookups(string code, string masked, List<(int, int, string)> edits)
    {
        var n = 0;
        foreach (Match m in Lookup.Matches(masked))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var end = SourceScanner.NextNonSpace(masked, close + 1);
            if (end >= masked.Length || masked[end] != ';') continue;
            var name = Regex.Escape(m.Groups["name"].Value);
            var scope = ScopeEnd(masked, end);
            var body = masked.Substring(end, scope - end);
            var checks = Regex.Matches(body, @"(?:(?:global::)?Apex\.System\.)?ApexStdlib\.(?<op>Eq|Neq)\(\s*" + name + @"\s*,\s*null\s*\)|(?<![\w.@])" + name + @"\s*(?<op>==|!=)\s*null\b");
            if (checks.Count == 0) continue;
            var writes = Regex.Matches(body, @"(?<![\w.@])" + name + @"\s*=(?!=)[^;]*;");
            if (writes.Any(w => w.Index > 0 && body[SourceScanner.PrevNonSpace(body, w.Index - 1)] is not (';' or '{' or '}'))) continue;
            if (Regex.IsMatch(body, @"(?:\+\+|--|\b(?:out|ref)\s+)" + name + @"\b|(?<![\w.@])" + name + @"\s*(?:\+\+|--|[-+*/]=)")) continue;

            var key = code.Substring(open + 1, close - open - 1);
            if (key.IndexOfAny(new[] { '(', '=' }) >= 0 || key.Contains("++") || key.Contains("--")) continue;
            var flag = "__mxnull" + n++;
            var map = m.Groups["map"].Value;
            edits.Add((m.Index, 0, "bool " + flag + " = " + Rt + "ApexText.Missing(" + map + ", " + key + "); "));
            foreach (Match c in checks)
                edits.Add((end + c.Index, c.Length, c.Groups["op"].Value is "Eq" or "==" ? flag : "!" + flag));
            foreach (Match w in writes)
                edits.Add((end + w.Index + w.Length, 0, " " + flag + " = false;"));
        }
    }

    private static int ScopeEnd(string masked, int from)
    {
        for (var i = from; i < masked.Length; i++)
        {
            if (masked[i] == '{')
            {
                var close = SourceScanner.FindClose(masked, i);
                if (close < 0) return masked.Length;
                i = close;
            }
            else if (masked[i] == '}') return i;
        }
        return masked.Length;
    }

    public static string EmitSources(List<string> classFiles, List<string> sources, List<string> triggerFiles)
    {
        var bodies = new Dictionary<string, string>();
        if (sources.Take(classFiles.Count).Any(s => s.Contains("ApexClass", StringComparison.OrdinalIgnoreCase)))
            for (var i = 0; i < classFiles.Count; i++) bodies[Path.GetFileNameWithoutExtension(classFiles[i])] = sources[i];
        if (sources.Take(classFiles.Count).Any(s => s.Contains("ApexTrigger", StringComparison.OrdinalIgnoreCase)))
            for (var i = 0; i < triggerFiles.Count; i++) bodies[Path.GetFileName(triggerFiles[i])] = sources[classFiles.Count + i];
        if (bodies.Count == 0) return null;
        using var buffer = new MemoryStream();
        using (var zip = new GZipStream(buffer, CompressionLevel.Fastest, true)) zip.Write(JsonSerializer.SerializeToUtf8Bytes(bodies));
        return "internal static class MoxygenApexSources\n{\n    [global::System.Runtime.CompilerServices.ModuleInitializer]\n    internal static void Register() => " +
            Rt + "ApexClassSources.Register(\"" + Convert.ToBase64String(buffer.ToArray()) + "\");\n}\n";
    }
}
