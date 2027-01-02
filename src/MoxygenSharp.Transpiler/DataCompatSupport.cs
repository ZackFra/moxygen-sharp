using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Transpiler support for Salesforce data semantics in user Apex.
internal static partial class DataCompatSupport
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private static readonly Regex MergeStatement = new(@"(?<=^|[;{}):]|\belse|\bdo)\s*(?<kw>merge)\s+(?=[A-Za-z_(])", I);
    private static readonly Regex InlineQuery = new(@"(?<![\w\.])Soql\.(?:query<(?<type>[\w\.]+)>|(?<agg>queryAggregate))\(@""", RegexOptions.Compiled);
    private static readonly Regex DynamicQuery = new(@"(?<![\w\.])(?:System\.)?(?:Database\s*\.\s*(?<fn>query|countQuery|getQueryLocator)|Search\s*\.\s*(?<fn>query|find))\s*\(", I);
    private static readonly Regex GlobalDescribe = new(@"(?<![\w\.])Schema\s*\.\s*getGlobalDescribe\s*\(", I);
    private static readonly Regex DescribeMap = new(@"(?<=\.)(?:fields|fieldSets)\s*\.\s*(getMap)\s*\(\s*\)(?!\s*\.\s*get\s*\(\s*\u0001)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex DescribeToken = new(@"(?<![\w\.])SObjectType\s*\.\s*(?<obj>[A-Za-z_]\w*)\b(?!\s*\()", RegexOptions.Compiled);
    private static readonly Regex DescribeField = new(@"\G\s*\.\s*fields\s*\.\s*(?<field>[A-Za-z_]\w*)\b(?!\s*\()", I);
    private static readonly Regex AggregateCall = new(@"(?<![\w\.])(COUNT_DISTINCT|COUNT|SUM|AVG|MIN|MAX|GROUPING)\s*\(", I);
    private static readonly Regex GroupBy = new(@"\bGROUP\s+BY\b", I);
    private static readonly Regex From = new(@"\bFROM\s+\w+", I);
    private static readonly Regex TypeDecl = new(@"\b(?:class|interface|struct)\s+(?<name>@?\w+)", RegexOptions.Compiled);
    private const string CsType = @"(?<type>[A-Za-z_@][\w\.]*(?:\s*<[\w\.<>,\s\?\[\]@]*>)?(?:\[\])*\??)";
    private static readonly Regex LocalDecl = new(@"(?<=^|[;{}:])\s*(?:const\s+)?" + CsType + @"\s+(?<name>@?[A-Za-z_]\w*)\s*(?<op>=(?!=)|;|,)", RegexOptions.Compiled);
    private static readonly Regex ParamDecl = new(@"^\s*(?:this\s+)?" + CsType + @"\s+(?<name>@?[A-Za-z_]\w*)\s*(?:=.*)?$", RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly HashSet<string> NotTypes = new()
    {
        "return", "new", "else", "throw", "case", "goto", "using", "yield", "await", "break", "continue", "default",
        "is", "as", "in", "out", "ref", "namespace", "class", "public", "private", "static", "do", "try", "finally"
    };

    public static string Convert(string apex, string ns, Func<string, string> transpile)
    {
        if (ns == "Moxygen")
        {
            apex = apex.Replace("if (databaseRecord.get('IsDeleted') == true)", "if (!DataCompatRuntime.IncludeDeleted && databaseRecord.get('IsDeleted') == true)");
            apex = apex.Replace("if (isExpectingNumeric && !isFieldNumeric) {", "if (isExpectingNumeric && !isFieldNumeric && !DataCompatRuntime.AllowsExtremum(currSelect.id)) {");
            foreach (var (cls, max) in new[] { ("class MinCalculator", "false"), ("class MaxCalculator", "true") })
            {
                if (!apex.Contains(cls)) continue;
                apex = apex.Replace("Decimal currValue = (Decimal) aggregateResult.get(alias);",
                    "if (DataCompatRuntime.IsNonNumeric(value)) { aggregateResult.put(alias, DataCompatRuntime.Extremum(aggregateResult.get(alias), value, " + max + ")); return aggregateResult; }\n        Decimal currValue = (Decimal) aggregateResult.get(alias);");
            }

            if (apex.Contains("class ComparableService"))
                apex = apex.Replace("if (objTypeList.size() == 1) {\n                    parentObjApiName = objTypeList[0]",
                    "if (objTypeList.size() == 1 && !DataCompatRuntime.IsOpenLookup(objApiName, dfr.getName()) && !DataCompatRuntime.IsQueueOwner(sObj, dfr.getName())) {\n                    parentObjApiName = objTypeList[0]");

            return transpile(apex);
        }

        var code = TriggerSemanticsSupport.Postprocess(transpile(RewriteMerge(apex)), ns);
        code = RewriteDescribe(code);
        code = RewriteInline(code);
        return RewriteDynamic(HoistScopedBinds(code));
    }

    // ---------- merge master duplicate; ----------

    private static string RewriteMerge(string apex)
    {
        if (apex == null || apex.IndexOf("merge", StringComparison.OrdinalIgnoreCase) < 0) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match m in MergeStatement.Matches(masked))
        {
            var start = m.Index + m.Length;
            var end = start;
            var split = -1;
            while (end < masked.Length && masked[end] != ';')
            {
                var c = masked[end];
                if (c is '(' or '[' or '{')
                {
                    var close = SourceScanner.FindClose(masked, end);
                    if (close < 0) { end = masked.Length; break; }
                    end = close + 1;
                    continue;
                }

                if (c is '=' or ')' or '}' or ',') { end = masked.Length; break; }
                if (split < 0 && char.IsWhiteSpace(c) && !Wide11BCompat.InsideNew(masked, start, end))
                {
                    var prev = masked[SourceScanner.PrevNonSpace(masked, end)];
                    var next = SourceScanner.NextNonSpace(masked, end);
                    if (prev != '.' && next < masked.Length && masked[next] is not ('.' or '[' or '(')) split = end;
                }

                end++;
            }

            if (end >= masked.Length || split < 0) continue;
            var master = apex.Substring(start, split - start).Trim();
            var dup = apex.Substring(split, end - split).Trim();
            var kw = m.Groups["kw"].Index;
            edits.Add((kw, end - kw, $"Soql.merge({master}, {dup})"));
        }

        return SourceScanner.Apply(apex, edits);
    }

    // ---------- Schema ----------

    private static string RewriteDescribe(string code)
    {
        if (code.Contains("getGlobalDescribe", StringComparison.OrdinalIgnoreCase))
        {
            code = SourceScanner.Apply(code, GlobalDescribe.Matches(SourceScanner.Mask(code, true))
                .Select(m => (m.Index, m.Length, "Schema.UserGlobalDescribe(")).ToList());
        }

        if (code.Contains("getMap", StringComparison.Ordinal))
        {
            code = SourceScanner.Apply(code, DescribeMap.Matches(SourceScanner.Mask(code, true))
                .Select(m => (m.Groups[1].Index, m.Groups[1].Length, "UserMap")).ToList());
        }

        if (!code.Contains("SObjectType", StringComparison.Ordinal)) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in DescribeToken.Matches(masked))
        {
            var obj = m.Groups["obj"].Value;
            var token = $"SchemaCatalog.GetType(\"{obj}\")";
            var field = DescribeField.Match(masked, m.Index + m.Length);
            if (field.Success)
            {
                edits.Add((m.Index, field.Index + field.Length - m.Index, $"{token}.getDescribe().fields.getMap().get(\"{field.Groups["field"].Value}\").getDescribe()"));
            }
            else if (Wide4DCompat.DescribeMember(masked, m.Index + m.Length) is { } member)
            {
                edits.Add((m.Index, m.Length + member.Length, token + member.Text));
            }
            else
            {
                edits.Add((m.Index, m.Length, token));
            }
        }

        return SourceScanner.Apply(code, edits);
    }

    // ---------- Inline SOQL ----------

    private static bool IsAggregate(string soql)
    {
        var chars = SourceScanner.Mask(soql, false).ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] != '(') continue;
            var text = new string(chars);
            if (!Regex.IsMatch(text.Substring(i + 1, Math.Min(20, text.Length - i - 1)), @"^\s*select\b", RegexOptions.IgnoreCase)) continue;
            var close = SourceScanner.FindClose(text, i);
            if (close < 0) break;
            for (; i <= close; i++) chars[i] = ' ';
            i--;
        }

        var top = new string(chars);
        var from = From.Match(top);
        return from.Success && (AggregateCall.IsMatch(top.Substring(0, from.Index)) || GroupBy.IsMatch(top, from.Index));
    }

    private static string RewriteInline(string code)
    {
        if (!code.Contains("Soql.query", StringComparison.Ordinal)) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in InlineQuery.Matches(code))
        {
            if (masked[m.Index] != 'S') continue;
            var literal = m.Index + m.Length - 2;
            var open = masked.IndexOf('(', m.Index);
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var head = m.Length - 3;
            if (m.Groups["agg"].Success)
            {
                edits.Add((m.Index, head, "Soql.aggregates"));
                continue;
            }

            var soql = code.Substring(literal + 2, SourceScanner.SkipTrivia(code, literal, true) - literal - 3);
            if (IsAggregate(soql) && (TargetsAggregate(masked, m.Index) || OrgACompat.ReadsAggregate(masked, close + 1)))
            {
                edits.Add((m.Index, head, "Soql.aggregates"));
                continue;
            }

            var before = SourceScanner.PrevNonSpace(masked, m.Index - 1);
            var after = SourceScanner.NextNonSpace(masked, close + 1);
            // Member access and explicit casts to a list keep the plain list.
            if (after < masked.Length && masked[after] is '.' or '[' or '?') continue;
            if (before >= 0 && masked[before] == ')') continue;
            edits.Add((m.Index, 0, "Soql.strict("));
            edits.Add((close + 1, 0, ")"));
        }

        return Apply(code, edits);
    }

    private static bool TargetsAggregate(string masked, int at)
    {
        var start = masked.LastIndexOfAny(new[] { ';', '{', '}' }, Math.Max(at - 1, 0)) + 1;
        var prefix = masked.Substring(start, at - start);
        if (prefix.Contains("AggregateResult")) return true;
        if (Regex.IsMatch(prefix, @"\breturn\s*$")) return EnclosingReturnType(masked, at)?.Contains("AggregateResult") == true;
        var assign = Regex.Match(prefix, @"^\s*(?:this\.)?(?<name>@?\w+)\s*=\s*$");
        return assign.Success && Regex.IsMatch(masked, @"AggregateResult>?\s+" + Regex.Escape(assign.Groups["name"].Value) + @"\b");
    }

    private static string Apply(string code, List<(int Start, int Length, string Text)> edits)
    {
        if (edits.Count == 0) return code;
        var sb = new StringBuilder(code);
        foreach (var e in edits.Select((e, i) => (e, i)).OrderByDescending(x => x.e.Start).ThenByDescending(x => x.i).Select(x => x.e))
        {
            sb.Remove(e.Start, e.Length).Insert(e.Start, e.Text);
        }

        return sb.ToString();
    }

    // ---------- Dynamic SOQL ----------

    private static string RewriteDynamic(string code)
    {
        if (!DynamicQuery.IsMatch(code)) return code;
        code = code.Replace("Soql.single<AggregateResult>(", "Soql.aggregateOne(");
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in DynamicQuery.Matches(masked))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var recv = Regex.Match(m.Value, @"\w+").Value;
            if (recv != "Database" && recv != "Search" && Regex.IsMatch(masked, @"\b(?!return\b|else\b|new\b)[A-Z]\w*\s+" + recv + @"\s*[=;,)]")) continue;
            var args = SourceScanner.SplitArgs(code.Substring(open + 1, close - open - 1), true);
            if (args.Count is < 1 or > 2 || args[0].Length == 0) continue;
            var fn = m.Value.Contains("Search", StringComparison.OrdinalIgnoreCase) && !m.Value.Contains("Database", StringComparison.OrdinalIgnoreCase)
                ? (m.Groups["fn"].Value.Equals("find", StringComparison.OrdinalIgnoreCase) ? "dynamicFind" : "dynamicSearch")
                : m.Groups["fn"].Value.ToLowerInvariant() switch
            {
                "query" => "dynamicQuery",
                "countquery" => "dynamicCount",
                _ => "dynamicLocator"
            };
            var scope = FindScope(masked, m.Index);
            var extra = new StringBuilder(", ").Append(scope.Owner);
            var literalOnly = Regex.IsMatch(args[0], @"^@?""(?:\\.|[^""\\])*""$");
            if (!literalOnly || args[0].Contains(':'))
            {
                foreach (var local in scope.Locals)
                {
                    var name = local.TrimStart('@');
                    if (name.EndsWith("_kw")) name = name.Substring(0, name.Length - 3);
                    if (literalOnly && !Regex.IsMatch(args[0], @":\s*" + Regex.Escape(name) + @"\b", RegexOptions.IgnoreCase)) continue;
                    extra.Append($", \"{name}\", (object){local}");
                }
            }

            if (!literalOnly || args[0].Contains(':')) NoteDeclared(extra, fn, scope.Owner, masked, m.Index);
            var target = fn == "dynamicQuery" ? SingleTarget(masked, m.Index, close) : null;
            var wrap = target == null ? "" : target == "AggregateResult" ? "Soql.aggregateOne(" : $"Soql.single<{target}>(";
            edits.Add((m.Index, m.Length - 1, wrap + "Soql." + fn));
            edits.Add((close, 0, extra.ToString()));
            if (target != null) edits.Add((close + 1, 0, ")"));
        }

        return Apply(code, edits);
    }

    // Reassignment and return of a dynamic query as a single record.
    private static string SingleTarget(string masked, int at, int close)
    {
        var after = SourceScanner.NextNonSpace(masked, close + 1);
        if (after >= masked.Length || masked[after] != ';') return null;
        var start = masked.LastIndexOfAny(new[] { ';', '{', '}' }, Math.Max(at - 1, 0)) + 1;
        var prefix = masked.Substring(start, at - start);
        string type = null;
        if (Regex.IsMatch(prefix, @"^\s*return\s*$")) type = EnclosingReturnType(masked, at);
        else
        {
            var assign = Regex.Match(prefix, @"^\s*(?:this\.)?(?<name>@?\w+)\s*=\s*$");
            if (assign.Success)
            {
                var decls = Regex.Matches(masked, @"(?<![\w\.<>])(?<type>[A-Z]\w*)\s+" + Regex.Escape(assign.Groups["name"].Value) + @"\s*[=;,)]");
                type = (decls.LastOrDefault(d => d.Index < at) ?? decls.FirstOrDefault())?.Groups["type"].Value;
            }
        }

        if (type == null || type is "ID" or "Object" or "Type" || !Regex.IsMatch(type, @"^[A-Z]\w*$")) return null;
        return type is "SObject" or "AggregateResult" || type.EndsWith("__c") || type.EndsWith("__mdt") || StandardObjects.Contains(type) || CatalogSchemaSupport.IsGenerated(type) ? type : null;
    }

    private static readonly HashSet<string> StandardObjects = new(typeof(ApexTranspiler)
        .GetField("StandardTypeNames", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)?.GetValue(null) as IEnumerable<string> ?? Array.Empty<string>());

    private static List<int> EnclosingBraces(string masked, int at)
    {
        var stack = new List<int>();
        for (var i = 0; i < at; i++)
        {
            if (masked[i] == '{') stack.Add(i);
            else if (masked[i] == '}' && stack.Count > 0) stack.RemoveAt(stack.Count - 1);
        }

        stack.Reverse();
        return stack;
    }

    // Text between the previous statement boundary and the brace.
    private static (string Text, int Start) Header(string masked, int brace)
    {
        var depth = 0;
        var i = brace - 1;
        for (; i >= 0; i--)
        {
            var c = masked[i];
            if (c is ')' or ']') depth++;
            else if (c is '(' or '[') depth--;
            else if (depth <= 0 && c is ';' or '{' or '}') break;
        }

        return (masked.Substring(i + 1, brace - i - 1), i + 1);
    }

    private static string EnclosingReturnType(string masked, int at)
    {
        var braces = EnclosingBraces(masked, at);
        for (var b = 0; b + 1 < braces.Count; b++)
        {
            if (!TypeDecl.IsMatch(Header(masked, braces[b + 1]).Text)) continue;
            var header = Regex.Replace(Header(masked, braces[b]).Text, @"^\s*(\[[^\]]*\]\s*)*", "");
            var m = Regex.Match(header, @"(?<type>[\w\.]+(?:<[\w\.<>,\s]*>)?)\s+@?\w+\s*\(");
            return m.Success ? m.Groups["type"].Value : null;
        }

        return null;
    }

    private static (string Owner, List<string> Locals) FindScope(string masked, int at)
    {
        var locals = new List<string>();
        var braces = EnclosingBraces(masked, at);
        var classIndex = braces.FindIndex(b => TypeDecl.IsMatch(Header(masked, b).Text));
        if (classIndex < 0) return ("null", locals);

        var path = braces.Skip(classIndex).Select(b => TypeDecl.Match(Header(masked, b).Text)).Where(t => t.Success).Select(t => t.Groups["name"].Value).Reverse();
        var owner = "typeof(" + string.Join(".", path) + ")";
        if (classIndex == 0) return (owner, locals);

        var member = Regex.Replace(Header(masked, braces[classIndex - 1]).Text, @"^\s*(\[[^\]]*\]\s*)*", "");
        if (!Regex.IsMatch(member, @"\bstatic\b") && !member.Contains('=')) owner = "this";

        for (var b = 0; b < classIndex; b++)
        {
            CollectLocals(masked, braces[b], at, locals);
            var (header, start) = Header(masked, braces[b]);
            // Skip attributes such as [SuppressWarnings("...")].
            var lead = Regex.Match(header, @"^\s*(\[[^\]]*\]\s*)*").Length;
            var open = header.IndexOf('(', lead);
            if (open < 0 || (b < classIndex - 1 && !Regex.IsMatch(header, @"^\s*(?:else\s+)?(?:foreach|for|catch)\s*\("))) continue;
            var close = SourceScanner.FindClose(masked, start + open);
            if (close < 0) continue;
            var inner = masked.Substring(start + open + 1, close - start - open - 1);
            if (b == classIndex - 1)
            {
                foreach (var p in SourceScanner.SplitArgs(inner, true))
                {
                    var pm = ParamDecl.Match(Regex.Replace(p, @"^\s*(\[[^\]]*\]\s*)*", ""));
                    if (pm.Success) Add(locals, pm);
                }
            }
            else
            {
                var lm = Regex.Match(inner, @"^\s*" + CsType + @"\s+(?<name>@?[A-Za-z_]\w*)\s*(?:\bin\b|=)");
                if (lm.Success) Add(locals, lm);
            }
        }

        return (owner, locals);
    }

    private static readonly Regex ScopedBind = new(@"(?<=[\s""(=]):\s*([A-Za-z_]\w*)", RegexOptions.Compiled);
    private static readonly Regex ScopedDecl = new(@"(?<=[;{}])(?<lead>\s*)(?<type>[A-Za-z_@][\w\.]*(?:<[\w\.<>,\s@]*>)?)\s+(?<name>@?[A-Za-z_]\w*)\s*=(?![=>])", RegexOptions.Compiled);

    // Dynamic SOQL can bind a local that was declared in an earlier, closed block of the same method.
    private static string HoistScopedBinds(string code)
    {
        if (!DynamicQuery.IsMatch(code) || !code.Contains(':')) return code;
        var names = new HashSet<string>(ScopedBind.Matches(code).Select(m => m.Groups[1].Value), StringComparer.OrdinalIgnoreCase);
        if (names.Count == 0) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        var bodies = new HashSet<int>();
        foreach (Match q in DynamicQuery.Matches(masked))
        {
            var braces = EnclosingBraces(masked, q.Index);
            var classIndex = braces.FindIndex(b => TypeDecl.IsMatch(Header(masked, b).Text));
            if (classIndex < 1) continue;
            var body = braces[classIndex - 1];
            if (!bodies.Add(body)) continue;
            var end = SourceScanner.FindClose(masked, body);
            if (end < 0) continue;
            var text = masked.Substring(body, end - body + 1);
            var queries = DynamicQuery.Matches(text).Select(x => x.Index).ToList();
            foreach (Match d in ScopedDecl.Matches(text))
            {
                var name = d.Groups["name"].Value;
                var type = d.Groups["type"].Value;
                if (!names.Contains(name.TrimStart('@')) || NotTypes.Contains(type) || type is "var" or "dynamic") continue;
                var inner = EnclosingBraces(text, d.Index);
                if (inner.Count < 2) continue;
                var blockEnd = SourceScanner.FindClose(text, inner[0]);
                if (blockEnd < 0 || !queries.Any(x => x > blockEnd)) continue;
                if (inner.Take(inner.Count - 1).Any(b => !Regex.IsMatch(Header(text, b).Text, @"^\s*(?:(?:else\s+)?if\s*\(|else\s*$|try\s*$|catch\s*\(|foreach\s*\(|for\s*\(|while\s*\()"))) continue;
                var bare = Regex.Escape(name.TrimStart('@'));
                if (Regex.Matches(text, @"(?<![\w\.])(?:\w+|[>\]?])\s+@?" + bare + @"\s*(?:[=;,){]|\bin\b)").Count(x => !Regex.IsMatch(x.Value, @"^(?:return|in|is|as|await|throw|case)\s")) != 1) continue;
                if (Regex.IsMatch(Header(masked, body).Text, @"(?<![\w.])@?" + bare + @"\b")) continue;
                var stop = d.Index + d.Length;
                while (stop < text.Length && text[stop] is not (';' or ','))
                {
                    if (text[stop] is '(' or '[' or '{') { stop = SourceScanner.FindClose(text, stop); if (stop < 0) break; }
                    stop++;
                }
                if (stop < 0 || stop >= text.Length || text[stop] != ';') continue;
                edits.Add((body + 1, 0, $" {type} {name} = default;"));
                var at = d.Groups["type"].Index;
                edits.Add((body + at, d.Groups["name"].Index - at, ""));
            }
        }
        return Apply(code, edits);
    }

    private static void Add(List<string> locals, Match m)
    {
        var name = m.Groups["name"].Value;
        if (!NotTypes.Contains(m.Groups["type"].Value) && !locals.Contains(name)) locals.Add(name);
    }

    private static void CollectLocals(string masked, int brace, int at, List<string> locals)
    {
        // Blank nested blocks and argument lists so only this block's statements remain.
        var chars = masked.Substring(brace + 1, at - brace - 1).ToCharArray();
        var depth = 0;
        var last = -1;
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c is '(' or '[' or '{') { depth++; if (depth == 1) chars[i] = '_'; else chars[i] = ' '; continue; }
            if (c is ')' or ']' or '}')
            {
                depth--;
                if (depth == 0 && c == '}') { chars[i] = '}'; last = i; }
                else chars[i] = ' ';
                continue;
            }

            if (depth > 0) chars[i] = ' ';
            else if (c == ';') last = i;
        }

        if (last < 0) return;
        var flat = new string(chars, 0, last + 1);
        foreach (Match m in LocalDecl.Matches(flat))
        {
            // An uninitialized local may not be definitely assigned here.
            if (m.Groups["op"].Value == ";") continue;
            Add(locals, m);
            var stop = flat.IndexOf(';', m.Index + m.Length);
            if (stop < 0) continue;
            var rest = flat.Substring(m.Index + m.Length, stop - m.Index - m.Length);
            foreach (Match more in Regex.Matches("," + (m.Groups["op"].Value == "," ? rest : rest.Contains(',') ? rest.Substring(rest.IndexOf(',')) : ""), @",\s*(?<name>@?[A-Za-z_]\w*)\s*=(?!=)"))
            {
                if (!locals.Contains(more.Groups["name"].Value)) locals.Add(more.Groups["name"].Value);
            }
        }
    }
}
