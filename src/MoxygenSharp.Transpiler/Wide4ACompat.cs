using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide4ACompat
{
    private static readonly Regex LoopHead = new(@"\G[\w\.:<>,\[\]\? ]+?\s+@?\w+\s+in\s", RegexOptions.Compiled);
    private static readonly Regex ReturnWord = new(@"\breturn\s", RegexOptions.Compiled);

    // Length of the statement text in front of a comparison operand: a foreach head or a braceless if body.
    public static int OperandPrefix(string text, int start, int end)
    {
        if (start > 0 && text[start - 1] == '(' && Regex.IsMatch(text.Substring(Math.Max(0, start - 12), Math.Min(12, start)), @"\bforeach\s*\($"))
        {
            var head = LoopHead.Match(text, start);
            if (head.Success && head.Index + head.Length <= end) return head.Length;
        }

        var span = text.Substring(start, end - start);
        if (!span.Contains("return", StringComparison.Ordinal) || span.TrimStart().StartsWith("return ", StringComparison.Ordinal)) return 0;
        var masked = SourceScanner.Mask(span, true);
        var depth = 0;
        var found = 0;
        for (var i = 0; i < masked.Length; i++)
        {
            var c = masked[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (depth == 0 && c == 'r' && (i == 0 || !char.IsLetterOrDigit(masked[i - 1]) && masked[i - 1] is not ('_' or '.' or '@')))
            {
                var m = ReturnWord.Match(masked, i);
                if (m.Success && m.Index == i) found = i + m.Length;
            }
        }

        return found;
    }

    // A cast in front of a bind operand, as in :(Id) row.get('Id').
    public static int CastOperand(string masked, int open, int close)
    {
        if (close <= open || !Regex.IsMatch(masked.Substring(open + 1, close - open - 1), @"^\s*[A-Za-z_][\w\.]*(\s*<[\w\.,\s<>]+>)?\s*$")) return -1;
        var next = SourceScanner.NextNonSpace(masked, close + 1);
        if (next >= masked.Length) return -1;
        if (masked[next] is '(' or '\u0001') return next;
        if (!SourceScanner.IsIdent(masked[next])) return -1;
        var word = Regex.Match(masked.Substring(next), @"^\w+").Value.ToLowerInvariant();
        return word is "and" or "or" or "order" or "group" or "limit" or "offset" or "with" or "for" or "having" or "all" or "update" or "using" or "in" or "not" ? -1 : next;
    }

    public const string Colon = "MXW4COLON";

    // Hides colons inside string literals from the legacy bind splitter.
    public static string HideColons(string query, string masked)
    {
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < query.Length; i++)
        {
            if (query[i] == ':' && masked[i] == '\u0001') sb.Append(Colon);
            else sb.Append(query[i]);
        }

        return sb.ToString();
    }

    private static readonly Regex Initializer = new(@"\b(?<name>\w+)\s*\((?<params>[^()]*)\)\s*:\s*(?<kind>this|base)\s*\(", RegexOptions.Compiled);

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        foreach (var r in results)
        {
            if (!r.Success || !File.Exists(r.OutputPath)) continue;
            var code = File.ReadAllText(r.OutputPath);
            var next = Fix(code);
            if (next != code) File.WriteAllText(r.OutputPath, next);
        }
    }

    // C# rejects dynamic arguments in constructor initializers.
    private static string StaticTriggerArgs(string masked, Match m, string args)
    {
        var parts = SourceScanner.SplitArgs(args, true);
        var target = m.Groups["name"].Value;
        if (m.Groups["kind"].Value == "base")
        {
            var parent = Regex.Match(masked, @"\bclass\s+" + target + @"\s*:\s*(?:[\w\.]*\.)?(?<b>\w+)");
            if (!parent.Success) return args;
            target = parent.Groups["b"].Value;
        }

        var candidates = Regex.Matches(masked, @"(?:public|private|protected|internal)\s+" + target + @"\s*\(([^()]*)\)\s*(?::|\{)")
            .Select(c => SourceScanner.SplitArgs(c.Groups[1].Value, true)).Where(p => p.Count == parts.Count).ToList();
        if (candidates.Count != 1) return args;
        var changed = false;
        for (var i = 0; i < parts.Count; i++)
        {
            if (!Regex.IsMatch(parts[i].Trim(), @"^Trigger\.(@new|old|newMap|oldMap)$")) continue;
            var type = Regex.Match(candidates[0][i].Trim(), @"^(?<t>(?:List|Map)<.*>)\s+@?\w+$");
            if (!type.Success) continue;
            parts[i] = "((" + type.Groups["t"].Value + ")(object)" + parts[i].Trim() + ")";
            changed = true;
        }

        return changed ? string.Join(", ", parts.Select(p => p.Trim())) : args;
    }

    private static string Fix(string code)
    {
        // Legacy testMethod members may sit in a class without @IsTest.
        if (code.Contains("[Test]") && !code.Contains("using Apex.ApexSharp.NUnit;"))
            code = new Regex(@"using Apex\.ApexSharp;").Replace(code, "using Apex.ApexSharp; using Apex.ApexSharp.NUnit;", 1);
        if (!code.Contains(": this(") && !code.Contains(": base(") && !code.Contains("QueryLocatorIterator")) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Initializer.Matches(masked))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var args = code.Substring(open + 1, close - open - 1);
            var fixedArgs = args.Contains("Trigger.") ? StaticTriggerArgs(masked, m, args) : args;
            if (fixedArgs != args) edits.Add((open + 1, args.Length, fixedArgs));

            // Apex accepts this(...) for the implicit constructors of a custom exception.
            var name = m.Groups["name"].Value;
            if (m.Groups["kind"].Value == "this" && name.EndsWith("Exception", StringComparison.OrdinalIgnoreCase)
                && Regex.IsMatch(masked, @"\bclass\s+" + name + @"\s*:\s*[\w\.]+Exception\b"))
            {
                var count = SourceScanner.SplitArgs(args, true).Count;
                var own = Regex.Matches(masked, @"(?<![\w\.])(?<!new\s+)" + name + @"\s*\(([^()]*)\)\s*(?::\s*(?:this|base)\s*\(|\{)");
                if (count is 1 or 2 && !own.Any(o => SourceScanner.SplitArgs(o.Groups[1].Value, true).Count == count))
                    edits.Add((m.Groups["kind"].Index, 4, "base"));
            }
        }

        foreach (Match m in Regex.Matches(masked, @"QueryLocatorIterator\s+@?\w+\s*=\s*"))
        {
            var from = m.Index + m.Length;
            var semi = masked.IndexOf(';', from);
            if (semi < 0) continue;
            var it = Regex.Match(masked.Substring(from, semi - from), @"\.iterator\(\s*\)\s*$");
            if (!it.Success) continue;
            var recv = code.Substring(from, it.Index);
            edits.Add((from, semi - from, "global::Apex.System.Wide4ARuntime.LocatorIterator(" + recv + ")"));
        }

        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits);
    }
}
