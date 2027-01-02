using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide6BCompat
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private const string Rt = "global::Apex.System.";

    private static string Edit(string code, string masked, Regex rx, Func<Match, string> f)
    {
        var edits = new List<(int, int, string)>();
        foreach (Match m in rx.Matches(masked))
            if (f(m) is { } text && text != m.Value) edits.Add((m.Index, m.Length, text));
        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits);
    }

    private static readonly Regex Query = new(@"\[\s*(?:select|find)\b", I);
    private static readonly Regex NotEqual = new(@"<>", RegexOptions.Compiled);
    private static readonly Regex TwoAccess = new(@"(?<=[;{}\])]\s*)(?:public|global)\s+protected\b", I);
    private static readonly Regex TypeField = new(@"(?<![\w.])(?<o>ObjectPermissions|FieldPermissions|RecordType|QueueSobject|ListView)\s*\.\s*SobjectType(?=\s*\.\s*getDescribe\s*\()", I);
    private static readonly Regex DescribeType = new(@"(?<=getDescribe\(\)\s*\.\s*)SObjectType\b(?!\s*\()", RegexOptions.Compiled);
    private static readonly Regex HtmlBody = new(@"(?<=\.\s*)(?<v>set|get)HtmlBody(?=\s*\()", I);
    private static readonly Regex BatchCast = new(@"\(\s*(?:Database\s*\.\s*)?Batchable\s*<\s*Object\s*>\s*\)\s*(?=[A-Za-z_])", I);
    private static readonly Regex Domain = new(@"(?<![\w.])System\s*\.\s*(Domain(?:Parser|Type)?)\b", I);
    private static readonly Regex OpenReturn = new(@"(?<=[;{}])\s*return\b[^;{}]*[\w)\]\u0001](?=\s*\})", I);
    private static readonly Regex Separator = new(@"(?<!\\)((?:\\\\)*)\\u(202[89]|0085)", I);

    public static string Source(string apex)
    {
        if (string.IsNullOrEmpty(apex)) return apex;
        // C# treats these characters as line breaks inside literals.
        if (apex.Contains("\\u20", StringComparison.Ordinal) || apex.Contains("\\u0085", StringComparison.Ordinal))
            apex = Regex.Replace(apex, @"'(?:\\.|[^'\\\n])*'", l => Separator.IsMatch(l.Value)
                ? "(" + Separator.Replace(l.Value, m => m.Groups[1].Value + "' + String.fromCharArray(new List<Integer>{" + Convert.ToInt32(m.Groups[2].Value, 16) + "}) + '") + ")"
                : l.Value);

        var masked = SourceScanner.Mask(apex, false);
        if (masked.Contains("<>"))
        {
            var queries = new List<(int, int)>();
            foreach (Match q in Query.Matches(masked))
                if (SourceScanner.FindClose(masked, q.Index) is var c and > 0) queries.Add((q.Index, c));
            apex = Edit(apex, masked, NotEqual, m => queries.Any(q => m.Index > q.Item1 && m.Index < q.Item2) ? null : "!=");
            masked = SourceScanner.Mask(apex, false);
        }
        string Apply(string text, Regex rx, Func<Match, string> f)
        {
            var next = Edit(text, masked, rx, f);
            if (!ReferenceEquals(next, text)) masked = SourceScanner.Mask(next, false);
            return next;
        }

        if (masked.Contains("protected", StringComparison.OrdinalIgnoreCase)) apex = Apply(apex, TwoAccess, _ => "public");
        if (masked.Contains("sobjecttype", StringComparison.OrdinalIgnoreCase))
        {
            apex = Apply(apex, TypeField, m => "Schema.getGlobalDescribe().get('" + m.Groups["o"].Value + "').getDescribe().fields.getMap().get('SobjectType')");
            apex = Apply(apex, DescribeType, _ => "getSObjectType()");
        }
        if (masked.Contains("htmlbody", StringComparison.OrdinalIgnoreCase))
            apex = Apply(apex, HtmlBody, m => m.Groups["v"].Value.ToLowerInvariant() + "HtmlBody");
        if (masked.Contains("batchable", StringComparison.OrdinalIgnoreCase) && BatchCast.IsMatch(masked))
        {
            var edits = new List<(int, int, string)>();
            foreach (Match m in BatchCast.Matches(masked))
            {
                var start = m.Index + m.Length;
                var end = OperandEnd(masked, start);
                if (end <= start) continue;
                edits.Add((m.Index, end - m.Index, "(Database.Batchable<Object>) Wide6BCompat.asBatch(" + apex.Substring(start, end - start) + ")"));
            }
            if (edits.Count > 0) { apex = SourceScanner.Apply(apex, edits); masked = SourceScanner.Mask(apex, false); }
        }
        if (masked.Contains("domain", StringComparison.OrdinalIgnoreCase)) apex = Apply(apex, Domain, m => m.Groups[1].Value.Equals("Domain", StringComparison.OrdinalIgnoreCase) ? "MxDomain" : m.Groups[1].Value);
        // Apex accepts a return statement that ends at the closing brace.
        if (masked.Contains("return", StringComparison.OrdinalIgnoreCase))
        {
            var edits = new List<(int, int, string)>();
            foreach (Match m in OpenReturn.Matches(masked))
            {
                var v = m.Value;
                if (v.Count(c => c == '(') != v.Count(c => c == ')') || v.Count(c => c == '[') != v.Count(c => c == ']')) continue;
                if (Regex.IsMatch(v, @"\bnew\s+[\w.<>,\s\[\]]+$", RegexOptions.IgnoreCase)) continue;
                edits.Add((m.Index + m.Length, 0, ";"));
            }
            if (edits.Count > 0) apex = SourceScanner.Apply(apex, edits);
        }
        return apex;
    }

    private static int OperandEnd(string m, int i)
    {
        while (i < m.Length)
        {
            if (SourceScanner.IsIdent(m[i]) || m[i] == '.') { i++; continue; }
            if (m[i] is '(' or '[' && SourceScanner.FindClose(m, i) is var c and > 0) { i = c + 1; continue; }
            break;
        }
        return i;
    }

    // `this.order < x` compares a member.
    public static bool MemberBefore(string text, int index)
    {
        var b = SourceScanner.PrevNonSpace(text, index - 1);
        if (b < 0 || text[b] != '.') return false;
        var e = SourceScanner.PrevNonSpace(text, b - 1);
        var s = e;
        while (s >= 0 && SourceScanner.IsIdent(text[s])) s--;
        var owner = text.Substring(s + 1, e - s);
        return owner is "this" or "base";
    }

    private static readonly Regex TriggerMethod = new(@"(?<=[;{}]|^)\s*(?:(?:private|public|protected|static)\s+)+[A-Za-z_][\w.]*(?:\s*<[^;{}()]*>)?(?:\s*\[\s*\])?\s+[A-Za-z_]\w*\s*\([^;{}()]*\)\s*\{", I);

    // Methods declared in a trigger body move beside run().
    public static string HoistTriggerMethods(ref string body)
    {
        if (!Regex.IsMatch(body, @"\b(private|public|static)\b", RegexOptions.IgnoreCase)) return "";
        var masked = SourceScanner.Mask(body, false);
        var hoisted = new System.Text.StringBuilder();
        var edits = new List<(int, int, string)>();
        var depth = 0;
        var at = 0;
        foreach (Match m in TriggerMethod.Matches(masked))
        {
            if (m.Index < at) continue;
            for (; at < m.Index; at++) depth += masked[at] == '{' ? 1 : masked[at] == '}' ? -1 : 0;
            if (depth != 0) continue;
            var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
            if (close < 0) continue;
            var text = body.Substring(m.Index, close - m.Index + 1).Trim();
            text = Regex.Replace(text, @"^(?:(?:private|public|protected|static)\s+)+", "public static ", RegexOptions.IgnoreCase);
            hoisted.Append(text).Append('\n');
            edits.Add((m.Index, close - m.Index + 1, "\n"));
            at = close + 1;
        }
        if (edits.Count > 0) body = SourceScanner.Apply(body, edits);
        return hoisted.ToString();
    }

    private static readonly Regex IdMember = new(@"(?m)^([ \t]*)((?:(?:public|private|protected|internal|readonly|new)\s+)+(?:ID|string|object)\s+ID\s*(?=[;={]))");
    private static readonly Regex IdSource = new(@"(?<=[;{}\])]\s*)(?:@\w+(?:\s*\([^)]*\))?\s*)*(?:(?:public|private|protected|global|final|webservice)\s+)*(?:Id|String|Object)\s+(Id|id|ID|iD)\s*(?=[;={])", RegexOptions.IgnoreCase);

    private static readonly Regex StartDecl = new(@"\bobject\s+start\s*\(\s*(?:(?:global::)?Apex\.System\.)?Database\.BatchableContext\b");
    private static readonly Regex StartLoop = new(@"\bforeach\s*\(\s*(?<t>[\w.]+)\s+@?\w+\s+in\s+(?<call>(?:new\s+[\w.]+\([^;()]*\)|@?\w+(?:\.\w+)?)\s*\.\s*start\s*\()");

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        var files = results.Where(r => r.Success && r.OutputPath != null).Select(r => r.OutputPath).Distinct().Where(File.Exists).Select(f => (f, File.ReadAllText(f))).ToList();
        var sources = results.Where(r => r.Success && r.OutputPath != null).DistinctBy(r => r.OutputPath).ToDictionary(r => r.OutputPath, r => r.SourcePath);
        for (var i = 0; i < files.Count; i++)
        {
            var (file, code) = files[i];
            if (!code.Contains(" ID", StringComparison.Ordinal) || !IdMember.IsMatch(code)) continue;
            var src = sources[file];
            if (src == null || !src.EndsWith(".cls", StringComparison.OrdinalIgnoreCase) || !File.Exists(src)) continue;
            var spelled = IdSource.Matches(SourceScanner.Mask(File.ReadAllText(src), false)).Select(m => m.Groups[1].Value).Distinct().ToList();
            if (spelled.Count != 1 || spelled[0] == "ID") continue;
            var next = IdMember.Replace(code, m => m.Groups[1].Value + "[" + Rt + "MxJsonName(\"" + spelled[0] + "\")] " + m.Groups[2].Value);
            File.WriteAllText(file, next);
            files[i] = (file, next);
        }
        if (!files.Any(x => x.Item2.Contains("BatchableContext") && StartDecl.IsMatch(x.Item2))) return;
        foreach (var (file, code) in files)
        {
            if (!code.Contains("start") || !StartLoop.IsMatch(code)) continue;
            var masked = SourceScanner.Mask(code, true);
            var edits = new List<(int, int, string)>();
            foreach (Match m in StartLoop.Matches(masked))
            {
                var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
                if (close < 0 || m.Groups["t"].Value == "var") continue;
                var after = SourceScanner.NextNonSpace(masked, close + 1);
                if (after >= masked.Length || masked[after] != ')') continue;
                edits.Add((m.Groups["call"].Index, 0, Rt + "Wide6BCompat.Rows<" + m.Groups["t"].Value + ">("));
                edits.Add((close + 1, 0, ")"));
            }
            if (edits.Count > 0) File.WriteAllText(file, SourceScanner.Apply(code, edits));
        }
    }

    private static readonly Regex LaterDeclarator = new(@",\s*(?<name>out|checked|unchecked|fixed|event|delegate|stackalloc)\s*=(?!=)");

    // Keyword-named locals declared after the first one in a declaration list.
    public static IEnumerable<string> LaterKeywordLocals(string masked) => LaterDeclarator.Matches(masked).Select(m => m.Groups["name"].Value);
}

internal static partial class CatalogSchemaSupport
{
    // Fields of newer agent objects that the bundled catalog lacks.
    private static readonly (string Object, string Field, string Type, string Target)[] LateFields =
    {
        ("Lead", "LastTransferDate", "DATETIME", null),
        ("GenAiPlannerDefinition", "LinkedBotVersionId", "REFERENCE", "BotVersion"),
        ("GenAiPluginInstructionDef", "DeveloperName", "STRING", null),
        ("GenAiPluginInstructionDef", "MasterLabel", "STRING", null),
        ("GenAiPluginInstructionDef", "Description", "TEXTAREA", null),
        ("GenAiPluginInstructionDef", "SortOrder", "INTEGER", null),
        ("GenAiPluginInstructionDef", "GenAiPluginDefinitionId", "REFERENCE", "GenAiPluginDefinition"),
    };

    private static void AddLateFields(IReadOnlyList<string> sources)
    {
        foreach (var (o, f, t, target) in LateFields)
        {
            if (!sources.Any(s => s != null && s.Contains(o, StringComparison.OrdinalIgnoreCase))) continue;
            if (Lookup(o) is not { } e || e.Find(f) != null) continue;
            Put(Overlay(o), new Apex.System.StandardCatalog.Field { Name = f, Type = t, ReferenceTo = target }, false);
        }
    }
}

internal sealed partial class StandardFieldRewriter
{
    // The declared spelling of a standard field reached through a relationship.
    private static string StandardSpelling(string type, string member)
    {
        if (!Declared.TryGetValue(type, out var map) || map.ContainsKey(member) || BaseMembers.Contains(member)) return null;
        foreach (var name in map.Keys)
            if (name.Length == member.Length && name.Equals(member, StringComparison.OrdinalIgnoreCase)) return name;
        return null;
    }
}
