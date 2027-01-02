using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Late rewrites for instanceof widening and null concatenation in user Apex.
internal static class ApexSemanticsSupport
{
    private const string Rt = "global::Apex.System.ApexInstanceOf.";
    private const string Path = @"(?:this\.)?@?[A-Za-z_]\w*(?:\.@?[A-Za-z_]\w*)*";
    private static readonly Regex NumberTest = new(@"(?<![\w.])ApexBoxing\.Plain\((?<v>[^()]*)\)\s+is\s+(?<t>long|decimal|double)\b(?!\s*(?:[\[?@A-Za-z_]))", RegexOptions.Compiled);
    private static readonly Regex TextTest = new(@"(?<![\w.@)\]?:])(?<!new\s)(?<v>" + Path + @")\s+is\s+string\b(?!\s*(?:(?:[\[?@]|(?!or\b)[A-Za-z_])))", RegexOptions.Compiled);
    private static readonly Regex ParseCall = new(@"(?<![\w.@])(?:(?:global::)?Apex\.System\.)?(Decimal|Integer|Long|Double|Boolean|Date|Datetime)\.valueOf(?=\s*\()", RegexOptions.Compiled);
    private static readonly Regex ValueTest = new(@"(?<![\w.@)\]?:])(?<!new\s)(?<v>" + Path + @")\s+is\s+(?<t>ID|Datetime)\b(?!\s*(?:[\[?@A-Za-z_]))", RegexOptions.Compiled);
    private static readonly Regex Concat = new("(?<=\\u0001)\\s*\\+\\s*(?<v>" + Path + @")(?=\s*[;)+,])", RegexOptions.Compiled);
    private static readonly Regex Decl = new(@"(?<![\w.<>?])(?<t>[A-Za-z_][\w.]*(?:<[\w.<>,?\s]*>)?\??)\s+(?<n>@?[A-Za-z_]\w*)\s*(?:[=;,)]|(?=\{\s*(?:(?:private|protected|internal|public)\s+)*(?:get|set)\b))", RegexOptions.Compiled);
    private static readonly Regex EnumDecl = new(@"\benum\s+@?(\w+)", RegexOptions.Compiled);

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        var files = results.Where(r => r.Success && File.Exists(r.OutputPath)).Select(r => (r.OutputPath, Code: File.ReadAllText(r.OutputPath))).ToList();
        var enums = new HashSet<string>(files.Where(f => f.Code.Contains("enum")).SelectMany(f => EnumDecl.Matches(f.Code).Select(m => m.Groups[1].Value)));
        foreach (var (file, original) in files)
        {
            var code = ForwardConstantSupport.Apply(original);
            if (!ReferenceEquals(code, original)) File.WriteAllText(file, code);
            var masked = SourceScanner.Mask(code, true);
            var edits = new List<(int, int, string)>();
            var tested = new HashSet<(string, string)>();
            foreach (Match m in NumberTest.Matches(masked))
            {
                var kind = m.Groups["t"].Value;
                edits.Add((m.Index, m.Length, Rt + "Is" + char.ToUpperInvariant(kind[0]) + kind[1..] + "(" + m.Groups["v"].Value + ")"));
            }

            if (code.Contains(".valueOf"))
                foreach (Match m in ParseCall.Matches(masked))
                    edits.Add((m.Index, m.Length, "global::Apex.System.ApexParse." + m.Groups[1].Value));

            if (code.Contains("BooleanValueOf"))
                foreach (Match m in Regex.Matches(masked, @"(?<![\w.@])(?:(?:global::)?Apex\.System\.)?ApexStdlib\.BooleanValueOf(?=\s*\()"))
                    edits.Add((m.Index, m.Length, "global::Apex.System.ApexParse.Boolean"));

            if (code.Contains("is string"))
                foreach (Match m in TextTest.Matches(masked))
                    edits.Add((m.Index, m.Length, Rt + "IsString(" + m.Groups["v"].Value + ")"));

            foreach (Match m in ValueTest.Matches(masked))
            {
                var v = m.Groups["v"].Value;
                var t = m.Groups["t"].Value;
                tested.Add((v, t));
                edits.Add((m.Index, m.Length, Rt + (t == "ID" ? "IsId(" : "IsDatetime(") + v + ")"));
            }

            if (code.Contains("Iterator<object>"))
                foreach (Match m in Regex.Matches(masked, @"(?<![\w.@)\]?:])(?<v>" + Path + @")\s+is\s+(?:(?:global::)?Apex\.System\.)?Iterator<object>(?!\s*(?:[\[?@A-Za-z_]))"))
                    edits.Add((m.Index, m.Length, "global::Apex.System.ApexIterable.IsIterator(" + m.Groups["v"].Value + ")"));

            if (code.Contains("SObject = "))
                foreach (Match m in Regex.Matches(masked, @"(?<=\b(?:Location|Address)SObject\s+@?\w+\s*=\s*(?:Soql\.strict\(\s*)?Soql\.\w+<)(?:Location|Address)(?=>)"))
                    edits.Add((m.Index + m.Length, 0, "SObject"));

            foreach (var (v, t) in tested)
                foreach (Match m in Regex.Matches(masked, @"\(" + t + @"\)\s*" + Regex.Escape(v) + @"(?=\s*[;,)])"))
                    edits.Add((m.Index, m.Length, Rt + (t == "ID" ? "ToId(" : "ToDatetime(") + v + ")"));

            if (code.Contains("getPopulatedFieldsAsMap") && !files.Any(f => Regex.IsMatch(f.Code, @"\s+getPopulatedFieldsAsMap\s*\(")))
                foreach (Match m in Regex.Matches(masked, @"(?<=\.)getPopulatedFieldsAsMap(?=\s*\(\s*\))"))
                    edits.Add((m.Index, m.Length, "UserPopulatedFields"));

            if (code.Contains("JSON") && !files.Any(f => Regex.IsMatch(f.Code, @"\bclass\s+JSON\b")))
                foreach (Match m in Regex.Matches(masked, @"(?:(?<![\w.])|(?<=Apex\.System\.))JSON\s*\.\s*(?<f>serialize(?:Pretty)?)(?=\s*\()"))
                {
                    var f = m.Groups["f"];
                    edits.Add((f.Index, f.Length, f.Value == "serialize" ? "UserSerialize" : "UserSerializePretty"));
                }

            if (code.Contains("ApexText.ToDouble(") && code.Contains("List<ApexDouble>"))
                foreach (Match m in Regex.Matches(masked, @"(?<![\w.])(@?\w+)\s*\[[^\];]*\]\s*=\s*global::Apex\.System\.ApexText\.(?<f>ToDouble)\("))
                {
                    if (!Regex.IsMatch(masked, @"List<ApexDouble>\s+" + Regex.Escape(m.Groups[1].Value) + @"\b")) continue;
                    var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
                    if (close < 0) continue;
                    var next = SourceScanner.NextNonSpace(masked, close + 1);
                    if (next < masked.Length && masked[next] == ';') edits.Add((m.Groups["f"].Index, 8, "ToNullableDouble"));
                }

            if (code.Contains("(ID)"))
                foreach (Match m in Regex.Matches(masked, @"(?<![\w)\]])\(ID\)\s*(?=@?\w+(?:\s*\.\s*@?\w+)*\s*\.\s*get\s*\()"))
                {
                    var start = m.Index + m.Length;
                    var open = masked.IndexOf('(', start);
                    var close = SourceScanner.FindClose(masked, open);
                    if (close < 0) continue;
                    var next = SourceScanner.NextNonSpace(masked, close + 1);
                    if (next < masked.Length && masked[next] is '.' or '[' or '?') continue;
                    if (edits.Any(e => e.Item1 < close + 1 && e.Item1 + e.Item2 > m.Index)) continue;
                    edits.Add((m.Index, m.Length, Rt + "ToId("));
                    edits.Add((close + 1, 0, ")"));
                }

            if (code.Contains("(ID)") && code.Contains("object "))
                foreach (Match m in Regex.Matches(masked, @"(?<![\w)\]])\(ID\)\s*(?<v>@?[A-Za-z_]\w*)(?=\s*[;,)])"))
                {
                    var v = m.Groups["v"].Value;
                    var name = Regex.Escape(v);
                    if (!Regex.IsMatch(masked, @"(?<![\w.<,])object\s+" + name + @"\s*[=;,)]")) continue;
                    var declared = Decl.Matches(masked).Where(d => d.Index < m.Index && d.Groups["n"].Value == v && d.Groups["t"].Value is not ("return" or "new" or "else" or "in" or "is" or "as" or "case" or "throw" or "out" or "ref" or "await" or "yield")).LastOrDefault();
                    if (declared?.Groups["t"].Value != "object") continue;
                    if (edits.Any(e => e.Item1 < m.Index + m.Length && e.Item1 + e.Item2 > m.Index)) continue;
                    edits.Add((m.Index, m.Length, Rt + "ToId(" + v + ")"));
                }

            if (code.Contains(".remove(") && code.Contains("List<"))
                foreach (Match m in Regex.Matches(masked, @"(?<![\w.])(?:this\.)?(?<r>@?[A-Za-z_]\w*)\.(?<f>remove)\("))
                {
                    var r = m.Groups["r"].Value;
                    var types = Decl.Matches(masked).Where(d => d.Groups["n"].Value == r && d.Groups["t"].Value is not ("return" or "new" or "else" or "in" or "is" or "as" or "case" or "throw" or "out" or "ref" or "await" or "yield"))
                        .Select(d => d.Groups["t"].Value).ToList();
                    if (types.Count == 0 || !types.All(t => Regex.IsMatch(t, @"^(?:global::)?(?:Apex\.System\.)?List<"))) continue;
                    if (Regex.IsMatch(masked, @"\bvar\s+" + Regex.Escape(r) + @"\b")) continue;
                    var f = m.Groups["f"];
                    if (edits.Any(e => e.Item1 < f.Index + f.Length && e.Item1 + e.Item2 > f.Index)) continue;
                    edits.Add((f.Index, f.Length, "RemoveAtIndex"));
                }

            if (code.Contains("operationType"))
                foreach (Match m in Regex.Matches(masked, @"(?<=(?<![=!<>])=\s*)(?:(?:global::)?Apex\.System\.)?Trigger\.operationType(?=\s*;)"))
                {
                    var target = Regex.Match(masked.Substring(Math.Max(0, m.Index - 200), Math.Min(200, m.Index)), @"(@?\w+)\s*=\s*$");
                    if (!target.Success) continue;
                    if (!Regex.IsMatch(masked, @"TriggerOperation\?\s+" + Regex.Escape(target.Groups[1].Value) + @"\b")) continue;
                    edits.Add((m.Index, m.Length, "global::Apex.System.Trigger.UserOperationType"));
                }

            // Booleans concatenate as "true" and "false".
            foreach (Match m in Regex.Matches(masked, "(?<=\\u0001)\\s*\\+\\s*(\\()"))
            {
                if (code[m.Index - 1] != '"') continue;
                var open = m.Groups[1].Index;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var next = SourceScanner.NextNonSpace(masked, close + 1);
                if (next >= masked.Length || masked[next] is not (';' or ')' or '+' or ',')) continue;
                var inner = masked.Substring(open + 1, close - open - 1);
                if (inner.Contains('?') || inner.Contains('\u0001')) continue;
                var boolean = Regex.IsMatch(inner, @"^ApexStdlib\.(?:Eq|Neq)\(") && SourceScanner.FindClose(inner, inner.IndexOf('(')) == inner.Length - 1;
                boolean |= Regex.IsMatch(inner, @"^[\w.\s]*(?:==|!=|<=|>=|&&|\|\|)[\w.\s=!<>&|]*$");
                if (!boolean) continue;
                edits.Add((open, 0, Rt + "Text"));
            }

            if (code.Contains(".get(") && code.Contains("Map<"))
                foreach (Match m in Regex.Matches(masked, "(?<=\\u0001)\\s*\\+\\s*(?<v>(?<r>(?:this\\.)?@?\\w+)\\.get\\()"))
                {
                    if (code[m.Index - 1] != '"') continue;
                    var r = m.Groups["r"].Value;
                    r = r.StartsWith("this.") ? r[5..] : r;
                    if (!Regex.IsMatch(masked, @"Map<[^;=()]+,\s*(?:string|object|ID|Date|Datetime)>\s+" + Regex.Escape(r) + @"\b")) continue;
                    var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
                    if (close < 0) continue;
                    var next = SourceScanner.NextNonSpace(masked, close + 1);
                    if (next >= masked.Length || masked[next] is not (';' or ')' or '+' or ',')) continue;
                    var start = m.Groups["v"].Index;
                    if (edits.Any(e => e.Item1 <= close + 1 && e.Item1 + e.Item2 >= start)) continue;
                    edits.Add((start, 0, Rt + "Text("));
                    edits.Add((close + 1, 0, ")"));
                }

            Dictionary<string, List<(int At, string Type)>> decls = null;
            foreach (Match m in Concat.Matches(masked))
            {
                if (code[m.Index - 1] != '"') continue;
                var v = m.Groups["v"];
                var name = v.Value.StartsWith("this.") ? v.Value[5..] : v.Value;
                if (name.Contains('.')) continue;
                if (decls == null)
                {
                    decls = new();
                    foreach (Match d in Decl.Matches(masked))
                    {
                        var type = d.Groups["t"].Value;
                        if (type is "return" or "new" or "else" or "in" or "is" or "as" or "case" or "throw" or "out" or "ref" or "await" or "yield") continue;
                        if (!decls.TryGetValue(d.Groups["n"].Value, out var list)) decls[d.Groups["n"].Value] = list = new();
                        list.Add((d.Index, type));
                    }
                }

                if (!decls.TryGetValue(name, out var found)) continue;
                var declared = found.LastOrDefault(d => d.At < m.Index).Type ?? found[0].Type;
                if (!Widens(declared, enums)) continue;
                edits.Add((v.Index, v.Length, Rt + "Text(" + v.Value + ")"));
            }

            if (edits.Count > 0) File.WriteAllText(file, SourceScanner.Apply(code, edits));
        }
    }

    private static bool Widens(string type, HashSet<string> enums)
    {
        if (Regex.IsMatch(type, @"^(?:global::)?(?:Apex\.System\.)?(?:List|Set|Map)<")) return true;
        if (type is "string" or "object" or "ID" or "Date" or "Datetime" or "SObject") return true;
        var bare = type.TrimEnd('?');
        return enums.Contains(bare[(bare.LastIndexOf('.') + 1)..]);
    }
}
