using System.Text.RegularExpressions;

namespace MoxygenSharp.Cli;

/// <summary>
/// Turns compiler messages into cluster keys. Runtime API names are kept so that each missing
/// API forms its own cluster; names declared by the project, signatures, generic arguments,
/// custom fields and numbers are generalized.
/// </summary>
internal sealed class CheckNormalizer
{
    private static readonly Regex Quoted = new(@"'([^']*)'", RegexOptions.Compiled);
    private static readonly HashSet<string> DeclarationCodes = new()
    {
        "CS0102", "CS0111", "CS0113", "CS0115", "CS0122", "CS0120", "CS0121", "CS0128", "CS0136", "CS0160", "CS0200",
        "CS0501", "CS0506", "CS0507", "CS0508", "CS0509", "CS0513", "CS0621", "CS0534", "CS0535", "CS0542", "CS0736",
        "CS0737", "CS0738", "CS0101", "CS0104", "CS0229", "CS0165", "CS0177", "CS0841", "CS1501", "CS7036",
        "CS1729", "CS1955", "CS1950", "CS0149", "CS0119", "CS1069", "CS1744", "CS1739", "CS1612", "CS0191"
    };

    private static readonly Regex Custom = new(@"__(c|mdt|e|b|r|x|s|pc|pr|kav)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private readonly HashSet<string> projectTypes;
    private readonly HashSet<string> runtimeTypes;
    private readonly HashSet<string> projectEnums;
    private readonly Dictionary<string, HashSet<string>> membersByType;
    private readonly HashSet<string> projectMembers;

    public CheckNormalizer(IEnumerable<string> projectTypes, IEnumerable<string> projectMembers, IEnumerable<string> runtimeTypes, IEnumerable<string> projectEnums, Dictionary<string, HashSet<string>> membersByType)
    {
        this.projectEnums = new HashSet<string>(projectEnums, StringComparer.Ordinal);
        this.membersByType = membersByType;
        this.runtimeTypes = new HashSet<string>(runtimeTypes, StringComparer.Ordinal);
        this.projectTypes = new HashSet<string>(projectTypes, StringComparer.Ordinal);
        this.projectMembers = new HashSet<string>(projectMembers, StringComparer.OrdinalIgnoreCase);
    }

    public static string[] QuotedParts(string message) => Quoted.Matches(message).Select(m => m.Groups[1].Value).ToArray();

    public static string Simple(string name)
    {
        var s = Strip(name);
        var i = s.LastIndexOf('.');
        return i < 0 ? s : s[(i + 1)..];
    }

    private static string Strip(string name)
    {
        var paren = name.IndexOf('(');
        if (paren > 0) name = name[..paren] + "(...)";
        string before;
        do { before = name; name = Regex.Replace(name, @"<[^<>]*>", ""); } while (name != before);
        return Regex.Replace(name, @"^(global::)?(Apex\.(System|SObjects)\.|UserApex\.)", "");
    }

    private bool IsProject(string name)
    {
        var head = Strip(name).Replace("(...)", "").Split('.')[0];
        return projectTypes.Contains(head) && !runtimeTypes.Contains(head) || Custom.IsMatch(head);
    }

    private string General(string name)
    {
        if (Regex.IsMatch(name, @"^\d+$")) return "N";
        var s = Strip(name);
        if (IsProject(name)) return s.EndsWith("(...)") ? "<member>(...)" : s.Contains('.') ? "<member>" : "<type>";
        return s;
    }

    private string TypeName(string name)
    {
        name = name.Trim();
        if (name.EndsWith("[]")) return TypeName(name[..^2]) + "[]";
        var open = name.IndexOf('<');
        if (open > 0 && name.EndsWith('>'))
        {
            var args = new List<string>();
            int depth = 0, start = open + 1;
            for (var i = start; i < name.Length - 1; i++)
            {
                if (name[i] == '<') depth++;
                else if (name[i] == '>') depth--;
                else if (name[i] == ',' && depth == 0) { args.Add(TypeName(name[start..i])); start = i + 1; }
            }
            args.Add(TypeName(name[start..^1]));
            return $"{TypeName(name[..open])}<{string.Join(", ", args)}>";
        }
        return IsProject(name) ? (Custom.IsMatch(name) ? "<custom object>" : "<type>") : Strip(name);
    }

    private bool CaseMismatch(string owner, string name) =>
        membersByType.TryGetValue(Simple(owner), out var members) && !members.Contains(name) && members.Contains(name, StringComparer.OrdinalIgnoreCase);

    private static string Missing(string owner, string name) => $"'{owner}.{name}' is not defined";

    public string Normalize(string code, string message)
    {
        var q = QuotedParts(message);
        switch (code)
        {
            case "CS0246" or "CS0103" when q.Length == 1:
                var type = Strip(q[0]);
                if (code == "CS0246" && type.EndsWith("Attribute") && type.Length > 9) type = type[..^9];
                if (IsProject(type) || code == "CS0103" && projectMembers.Contains(type)) type = "<name>";
                return $"'{type}' is not defined";
            case "CS1061" or "CS0117" or "CS1929" when q.Length >= 2:
                if (IsProject(q[0]))
                {
                    if (projectEnums.Contains(Simple(q[0])) && q[1] is "name" or "values" or "valueOf" or "ordinal" or "toString")
                        return $"'<enum>' does not contain a definition for '{q[1]}'";
                    if (CaseMismatch(q[0], q[1])) return "'<type>' member referenced with different letter case";
                    return $"'<type>' does not contain a definition for '{(Custom.IsMatch(q[1]) || projectMembers.Contains(q[1]) ? "<member>" : q[1])}'";
                }
                var member = Custom.IsMatch(q[1]) ? "<custom object or field>" : q[1];
                return code == "CS0117" ? Missing(General(q[0]), member) : $"'{General(q[0])}' does not contain a definition for '{member}'";
            case "CS0426" or "CS0234" when q.Length >= 2:
                if (IsProject(q[1]) && CaseMismatch(q[1], Strip(q[0]))) return "'<type>' inner type referenced with different letter case";
                var inner = Custom.IsMatch(q[0]) ? "<custom object or field>" : IsProject(q[1]) ? "<type>" : Strip(q[0]);
                return Missing(IsProject(q[1]) ? "<type>" : General(q[1]), inner);
            case "CS0535" or "CS0534" or "CS0736" or "CS0737" or "CS0738" when q.Length >= 2:
                var target = General(q[1]);
                var reason = code switch
                {
                    "CS0738" => " (return type mismatch)",
                    "CS0737" => " (member is not public)",
                    "CS0736" => " (member is static)",
                    _ => ""
                };
                return $"'<type>' does not implement '{target}'{reason}";
            case "CS1503" when q.Length == 2:
                return $"Argument cannot convert from '{TypeName(q[0])}' to '{TypeName(q[1])}'";
            case "CS0029" or "CS0266" or "CS0030" when q.Length == 2:
                var k = 0;
                return Quoted.Replace(message, _ => $"'{TypeName(q[k++])}'");
            case "CS0118" or "CS0119" when q.Length >= 1:
                return Quoted.Replace(message, m => $"'{(IsProject(m.Groups[1].Value) || projectMembers.Contains(m.Groups[1].Value) ? "<member>" : Strip(m.Groups[1].Value))}'");
            case "CS0501" when q.Length == 1:
                var kind = Regex.Match(q[0], @"\.(get|set)$");
                return $"'{(kind.Success ? "<member>." + kind.Groups[1].Value : "<member>")}' must declare a body because it is not marked abstract, extern, or partial";
        }

        var declaration = DeclarationCodes.Contains(code);
        var index = 0;
        var result = Quoted.Replace(message, m =>
        {
            var value = m.Groups[1].Value;
            index++;
            if (declaration && Regex.IsMatch(value, @"^[\w.<>,\[\] ?]+(\(.*\))?$") && value is not ("protected" or "public" or "private" or "internal" or "int" or "string" or "bool" or "object" or "decimal" or "double" or "long"))
            {
                if (code is "CS1501" or "CS7036" or "CS1729" or "CS0121") return $"'{(projectMembers.Contains(Simple(value)) || IsProject(value) ? "<member>" : Strip(value))}'";
                if (code == "CS0508" && index == 2) return $"'{General(value)}'";
                return index == 1 || value.Contains('(') || value.Contains('.') || IsProject(value) ? "'<member>'" : $"'{Strip(value)}'";
            }
            return $"'{General(value)}'";
        });
        return Regex.Replace(result, @"\b\d+\b", "N");
    }

    /// <summary>Syntax errors are grouped by the generated-code pattern that caused them when it is recognizable.</summary>
    public static string NormalizeSyntax(string message, string region, string line)
    {
        if (Regex.IsMatch(region, @"Soql\.\w+\(\s*as\s+(user|system)\b", RegexOptions.IgnoreCase)) return "Invalid C# from DML access mode (as user / as system)";
        if (Regex.IsMatch(line, @"[!=]==") || Regex.IsMatch(region, @"[!=]==") && message.Contains("'='")) return "Invalid C# from exact equality operator (=== / !==)";
        if (Regex.IsMatch(line, @"^\s*final\s+[\w<]")) return "Invalid C# from 'final' local variable";
        if (Regex.IsMatch(line, @"^\s*\[.*""")) return "Invalid C# from annotation parameters";
        var keyword = Regex.Match(message, @"Invalid token '(\w+)'");
        if (keyword.Success) return $"Invalid C# from identifier '{keyword.Groups[1].Value}' (C# keyword)";
        if (Regex.IsMatch(region, @"\)\s*\}") && Regex.IsMatch(region, @"new\s+\w+\s*\{")) return "Invalid C# from SObject constructor inside a call or initializer";
        if (Regex.IsMatch(region, @"ApexEquals\.N?eq\(")) return "Invalid C# from equality rewrite (ApexEquals)";
        if (Regex.IsMatch(line, @"\.\s*(new|base|object|string|event|params|lock|operator|checked|fixed|internal|namespace|ref|out|in|is|as|default|delegate|implicit|explicit|readonly|sealed|struct|typeof|unchecked|unsafe|using|byte|char|decimal|float|uint|ulong|ushort|sbyte|bool|int)\b"))
            return "Invalid C# from member named like a C# keyword";
        return Regex.Replace(message, @"\b\d+\b", "N");
    }

    public static string NormalizeTranspile(string message)
    {
        var m = Regex.Replace(message ?? "(no message)", @";?\s*recently consumed:.*$", "");
        m = Regex.Replace(m, @"\(?\s*[Ll]ine \d+,? [Cc]olumn \d+\s*\)?", "");
        m = Regex.Replace(m, @"(/|[A-Za-z]:\\)[^\s:']+", "<path>");
        return Regex.Replace(m, @"\b\d+\b", "N").Trim();
    }
}
