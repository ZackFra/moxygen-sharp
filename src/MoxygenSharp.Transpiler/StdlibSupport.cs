using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Standard library rewrites applied to user Apex only. Moxygen's own sources keep their legacy behavior.
internal static class StdlibSupport
{
    private static readonly string[] BuiltinEnums =
    {
        "RoundingMode", "AccessType", "Quiddity", "JSONToken", "TriggerOperation", "LoggingLevel", "XmlTag", "DisplayType", "SoapType"
    };

    private static readonly Regex Qualifier = new(@"(?<![\w\.])System\.(Comparable|Comparator|TimeZone|Location|Address|Crypto|EncodingUtil|Blob|Assert|JSON|Math|Pattern|Matcher|Limits|UserInfo|Iterable|Iterator|LoggingLevel|AccessType|TriggerOperation|List|Set|Map|Date|Datetime|Time|Type|Test)\b");
    private static readonly Regex ArrayType = new(@"(?<![\w\.\]\)])(?<type>[A-Za-z_][\w\.]*)\[\]");
    private static readonly Regex SizedArray = new(@"\bnew\s+(?<type>[A-Za-z_][\w\.]*)\[(?!\])");
    private static readonly Regex ClassHeader = new(@"\bclass\s+(?<name>\w+)\s*(?::\s*(?<bases>[^{]+))?\{");

    public static void Apply(string dir, string ns)
    {
        if (ns == "Moxygen") return;
        var files = Directory.GetFiles(dir, "*.cs").Where(f => !Path.GetFileName(f).StartsWith("Moxygen", StringComparison.Ordinal)).ToList();
        var sources = files.ToDictionary(f => f, File.ReadAllText);
        var enums = new HashSet<string>(BuiltinEnums, StringComparer.Ordinal);
        var classes = new HashSet<string>(StringComparer.Ordinal);
        var custom = new HashSet<string>(StringComparer.Ordinal);
        foreach (var code in sources.Values)
        {
            var masked = SourceScanner.Mask(code, true);
            foreach (Match m in Regex.Matches(masked, @"\benum\s+(\w+)")) enums.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(masked, @"\b(?:class|interface)\s+(\w+)")) classes.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(masked, @"(?m)^[ \t]*(?:(?:public|private|protected|internal|static|virtual|override|abstract|new)\s+)*[\w<>\[\],\.\?]+[ \t]+(split|sort|format|formatGmt)\s*\("))
            {
                if (!Regex.IsMatch(m.Value.TrimStart(), @"^(return|new|else|await)\b")) custom.Add(m.Groups[1].Value);
            }
        }

        foreach (var file in files)
        {
            var code = sources[file];
            code = Rewrite(code, Qualifier, m => m.Groups[1].Value);
            code = RewriteArrays(code);
            code = FixListCasts(code);
            code = Rewrite(code, new Regex(@"\bApexEquals\.(Eq|Neq)\("), m => "ApexStdlib." + m.Groups[1].Value + "(");
            if (!classes.Contains("Assert"))
            {
                code = Rewrite(code, new Regex(@"(?<![\w\.])Assert\.(areEqual|areNotEqual)\s*\("), m => "ApexAssert." + m.Groups[1].Value + "(");
            }

            code = Rewrite(code, new Regex(@"\bApex\.System\.System\.(assertEquals|assertNotEquals)\s*\("), m => m.Groups[1].Value == "assertEquals" ? "ApexAssert.areEqual(" : "ApexAssert.areNotEqual(");
            code = Rewrite(code, new Regex(@"(?<![\w\.])(?:bool|Boolean)\.valueOf\s*\("), _ => "ApexStdlib.BooleanValueOf(");
            code = Rewrite(code, new Regex(@"(?<![\w\.])string\.(fromCharArray|getCommonPrefix|isNotEmpty|isEmpty|isBlank|isNotBlank|join|format|escapeSingleQuotes)\s*\("), m => "String." + m.Groups[1].Value + "(");
            code = Rewrite(code, new Regex(@"(?<![\w\.])(?<type>[A-Za-z_]\w*(?:\.\w+)*)\.(?<method>values|valueOf)\s*\("), m =>
            {
                var type = m.Groups["type"].Value;
                var simple = type.Substring(type.LastIndexOf('.') + 1);
                if (!enums.Contains(simple)) return m.Value;
                return (m.Groups["method"].Value == "values" ? "ApexEnums.Values<" : "ApexEnums.ValueOf<") + type + ">(";
            });
            var current = SourceScanner.Mask(code, true);
            code = Rewrite(code, new Regex(@"(?<!\?)\.(split|sort|format|formatGmt)\s*\("), m =>
            {
                var name = m.Groups[1].Value;
                if (custom.Contains(name)) return m.Value;
                var end = m.Index;
                var start = end;
                while (start > 0 && SourceScanner.IsIdent(current[start - 1])) start--;
                var receiver = current.Substring(start, end - start);
                if (receiver is "String" or "string" or "Integer" or "base" or "Pattern") return m.Value;
                if (name == "format")
                {
                    var next = SourceScanner.NextNonSpace(current, m.Index + m.Length);
                    if (next < current.Length && current[next] == ')') return m.Value;
                }

                return ".apex" + char.ToUpperInvariant(name[0]) + name.Substring(1) + "(";
            });
            code = FixObjectOverrides(code);
            if (code != sources[file]) File.WriteAllText(file, code);
        }
    }

    private static string Rewrite(string code, Regex regex, Func<Match, string> replace)
    {
        if (!regex.IsMatch(code)) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in regex.Matches(masked))
        {
            var replacement = replace(m);
            if (replacement != m.Value) edits.Add((m.Index, m.Length, replacement));
        }

        return SourceScanner.Apply(code, edits);
    }

    private static bool KeepArray(string type) => type.StartsWith("Messaging.", StringComparison.Ordinal) || type.StartsWith("global", StringComparison.Ordinal) || type == "byte";

    // Apex arrays are lists. Initializer literals passed straight to a call stay arrays for runtime APIs that take them.
    private static string RewriteArrays(string code)
    {
        if (!code.Contains('[')) return code;
        var source = SourceScanner.Mask(code, true);
        code = Rewrite(code, ArrayType, m =>
        {
            var type = m.Groups["type"].Value;
            if (KeepArray(type)) return m.Value;
            var before = SourceScanner.PrevNonSpace(source, m.Index - 1);
            if (before >= 3 && source.Substring(before - 2, 3) == "new")
            {
                var prior = SourceScanner.PrevNonSpace(source, before - 3);
                if (prior >= 0 && source[prior] is '(' or ',') return m.Value;
            }

            return "List<" + type + ">";
        });

        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in SizedArray.Matches(masked))
        {
            var type = m.Groups["type"].Value;
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0 || KeepArray(type)) continue;
            edits.Add((m.Index, open - m.Index + 1, "List<" + type + ">.Sized("));
            edits.Add((close, 1, ")"));
        }

        return SourceScanner.Apply(code, edits);
    }

    // The earlier rewrite wraps only the first identifier of a cast operand.
    private static string FixListCasts(string code)
    {
        const string call = "ApexLists.AsObjectList(";
        var at = code.IndexOf(call, StringComparison.Ordinal);
        while (at >= 0)
        {
            var masked = SourceScanner.Mask(code, true);
            var open = at + call.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) break;
            var end = close + 1;
            while (end < masked.Length)
            {
                var c = masked[end];
                if (c is '(' or '[')
                {
                    var stop = SourceScanner.FindClose(masked, end);
                    if (stop < 0) break;
                    end = stop + 1;
                }
                else if (c == '.' && end + 1 < masked.Length && SourceScanner.IsIdent(masked[end + 1]))
                {
                    end++;
                    while (end < masked.Length && SourceScanner.IsIdent(masked[end])) end++;
                }
                else break;
            }

            if (end > close + 1)
            {
                code = code.Substring(0, close) + code.Substring(close + 1, end - close - 1) + ")" + code.Substring(end);
            }

            at = code.IndexOf(call, open, StringComparison.Ordinal);
        }

        return code;
    }

    // Apex accepts override on equals and hashCode even when no Apex base class declares them.
    private static string FixObjectOverrides(string code)
    {
        if (!code.Contains("override")) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match cls in ClassHeader.Matches(masked))
        {
            var bases = cls.Groups["bases"].Value.Trim();
            if (bases.Length > 0 && !Regex.IsMatch(bases, @"^(Comparable|Comparator<|Queueable|Iterable<|Callable)")) continue;
            var open = cls.Index + cls.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            foreach (Match m in Regex.Matches(masked.Substring(open, close - open), @"\boverride\s+(?=(?:bool|int)\s+(?:equals|hashCode)\s*\()"))
            {
                edits.Add((open + m.Index, m.Length, "virtual "));
            }
        }

        return SourceScanner.Apply(code, edits.Distinct().ToList());
    }
}
