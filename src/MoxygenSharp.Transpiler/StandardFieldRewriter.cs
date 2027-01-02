using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Routes member access to custom fields on standard objects through the
// generated MoxygenFields() accessors.
internal sealed partial class StandardFieldRewriter
{
    private const string TypePattern = @"[A-Za-z_][\w\.]*(?:<[\w\.<>,\s\?]+>)?\??";
    private static readonly Regex AccessPattern = new(@"(\??)\s*\.\s*([A-Za-z]\w*__[pP]?[cCrRsS])\b(?!\s*\()", RegexOptions.Compiled);
    private static readonly Regex Declaration = new(@"(?<![\w\.])(" + TypePattern + @")\s+(@?\w+)\s*(?==(?!=)|;|,|\)|\{|\bin\b)", RegexOptions.Compiled);
    private static readonly Regex Method = new(@"(?<![\w\.])(" + TypePattern + @")\s+(\w+)\s*\(", RegexOptions.Compiled);
    private static readonly Regex ClassPattern = new(@"\b(?:class|interface)\s+(\w+)[^{;]*\{", RegexOptions.Compiled);
    private static readonly Regex Initializer = new(@"\bnew\s+(\w+)\s*(?:\(\s*\))?\s*\{", RegexOptions.Compiled);
    private static readonly Regex Assignment = new(@"^\s*(\w+)\s*=(?!=)", RegexOptions.Compiled);
    private static readonly Regex DescribeToken = new(@"(?<![\w\.])SObjectType\s*\.\s*(\w+)\s*\.\s*fields\s*\.\s*(\w+__p?[cs])\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly HashSet<string> Keywords = new() { "return", "new", "in", "is", "as", "case", "else", "throw", "goto", "using", "namespace", "class", "out", "ref", "yield", "await", "var" };

    private readonly Dictionary<string, Dictionary<string, StandardMember>> members;
    private readonly Dictionary<string, StandardMember> shared;
    private readonly HashSet<string> standardNames;
    private readonly Dictionary<string, string> customTypes;
    private readonly Dictionary<string, Dictionary<string, string>> classes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> globals = new(StringComparer.Ordinal);
    private readonly HashSet<string> apexMembers = new(StringComparer.OrdinalIgnoreCase);

    public StandardFieldRewriter(Dictionary<string, Dictionary<string, StandardMember>> members, Dictionary<string, StandardMember> shared, HashSet<string> standardNames, Dictionary<string, string> customTypes)
    {
        this.members = members;
        this.shared = shared;
        this.standardNames = standardNames;
        this.customTypes = customTypes;
    }

    public void Rewrite(IReadOnlyList<string> files)
    {
        var sources = files.Distinct().ToDictionary(file => file, File.ReadAllText);
        foreach (var code in sources.Values)
        {
            Index(SourceScanner.Mask(code, true));
        }

        foreach (var (file, code) in sources)
        {
            if (!code.Contains("__", StringComparison.Ordinal))
            {
                continue;
            }

            var updated = RewriteFile(code);
            if (updated != code)
            {
                File.WriteAllText(file, updated);
            }
        }
    }

    private void Index(string masked)
    {
        foreach (Match match in ClassPattern.Matches(masked))
        {
            var open = match.Index + match.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0)
            {
                continue;
            }

            var body = TopLevel(masked, open, close);
            if (!classes.TryGetValue(match.Groups[1].Value, out var map))
            {
                classes[match.Groups[1].Value] = map = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            foreach (Match member in Declaration.Matches(body))
            {
                if (Keywords.Contains(member.Groups[1].Value)) continue;
                map[member.Groups[2].Value] = member.Groups[1].Value;
                globals.TryAdd(member.Groups[2].Value, member.Groups[1].Value);
                if (shared.ContainsKey(member.Groups[2].Value)) apexMembers.Add(member.Groups[2].Value);
            }

            foreach (Match member in Method.Matches(body))
            {
                if (Keywords.Contains(member.Groups[1].Value)) continue;
                map[member.Groups[2].Value + "()"] = member.Groups[1].Value;
                globals.TryAdd(member.Groups[2].Value + "()", member.Groups[1].Value);
            }
        }
    }

    // Blanks nested blocks so only the class's own members remain.
    private static string TopLevel(string masked, int open, int close)
    {
        var chars = masked.Substring(open + 1, close - open - 1).ToCharArray();
        var depth = 0;
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c == '{')
            {
                if (depth++ > 0) chars[i] = ' ';
            }
            else if (c == '}')
            {
                if (--depth > 0) chars[i] = ' ';
            }
            else if (depth > 0)
            {
                chars[i] = ' ';
            }
        }

        return new string(chars);
    }

    private Dictionary<string, string> current;

    private string RewriteFile(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        current = classes.GetValueOrDefault(ClassPattern.Match(masked).Groups[1].Value);
        var scope = new List<(int Index, string Name, string Type)>();
        foreach (Match match in Declaration.Matches(masked))
        {
            if (!Keywords.Contains(match.Groups[1].Value))
            {
                scope.Add((match.Index, match.Groups[2].Value, match.Groups[1].Value));
            }
        }

        var edits = new List<(int Start, int Length, string Replacement)>();
        foreach (Match match in DescribeToken.Matches(masked))
        {
            var owner = StandardSchema.Canonical(match.Groups[1].Value);
            if (owner != null && members.TryGetValue(owner, out var map) && map.ContainsKey(match.Groups[2].Value))
            {
                edits.Add((match.Index, match.Length, "SchemaCatalog.GetType(\"" + owner + "\").getDescribe().fields.getMap().get(\"" + match.Groups[2].Value + "\").getDescribe()"));
            }
        }

        foreach (Match match in AccessPattern.Matches(masked))
        {
            var name = match.Groups[2];
            if (!shared.TryGetValue(name.Value, out var member) || edits.Any(edit => name.Index >= edit.Start && name.Index < edit.Start + edit.Length))
            {
                continue;
            }

            var end = SourceScanner.PrevNonSpace(masked, match.Index - 1);
            if (end < 0)
            {
                continue;
            }

            var start = ReceiverStart(masked, end);
            var receiver = masked.Substring(start, end - start + 1);
            var type = Infer(receiver, scope, match.Index);
            if (!ShouldRewrite(type, member.Name))
            {
                continue;
            }

            var safe = match.Groups[1].Length > 0;
            if (!safe && IsDynamic(receiver))
            {
                edits.Add((start, 0, "((SObject)("));
                edits.Add((end + 1, name.Index + name.Length - end - 1, "))." + Access + member.Name));
                continue;
            }

            edits.Add((name.Index, name.Length, Access + member.Name));
        }

        return RewriteInitializers(ApplyEdits(code, edits), 0);
    }

    // Insertions at the same index must precede replacements that start there.
    private static string ApplyEdits(string code, List<(int Start, int Length, string Replacement)> edits)
    {
        if (edits.Count == 0) return code;
        var builder = new StringBuilder(code.Length + edits.Count * 16);
        var at = 0;
        foreach (var edit in edits.OrderBy(e => e.Start).ThenBy(e => e.Length))
        {
            if (edit.Start < at) continue;
            builder.Append(code, at, edit.Start - at).Append(edit.Replacement);
            at = edit.Start + edit.Length;
        }

        return builder.Append(code, at, code.Length - at).ToString();
    }

    private static bool IsDynamic(string receiver) =>
        Regex.IsMatch(receiver, @"\.\s*clone\s*\([^()]*\)$") || Regex.IsMatch(receiver, @"^Trigger\s*\.\s*@?(new|old)");

    private bool IsSObject(string type) => type != null && (type == "SObject" || members.ContainsKey(type) || StandardSchema.Canonical(type) != null);

    private bool ShouldRewrite(string type, string name)
    {
        if (type != null && classes.ContainsKey(Simple(type)))
        {
            return false;
        }

        if (type != null && customTypes.ContainsKey(type) && members.TryGetValue(type, out var own) && own.ContainsKey(name))
        {
            return false;
        }

        if (IsSObject(type))
        {
            return true;
        }

        return standardNames.Contains(name) && !apexMembers.Contains(name);
    }

    private string RewriteInitializers(string code, int depth)
    {
        var masked = SourceScanner.Mask(code, true);
        var builder = new StringBuilder(code.Length);
        var at = 0;
        foreach (Match match in Initializer.Matches(masked))
        {
            if (match.Index < at) continue;
            var owner = strict ? match.Groups[1].Value : StandardSchema.Canonical(match.Groups[1].Value);
            if (owner == null || !members.TryGetValue(owner, out var map)) continue;
            var open = match.Index + match.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;

            var kept = new List<string>();
            var moved = new StringBuilder();
            var variable = "__moxygen" + depth;
            foreach (var arg in SourceScanner.SplitArgs(code.Substring(open + 1, close - open - 1), true))
            {
                if (arg.Length == 0) continue;
                var assignment = Assignment.Match(arg);
                if (assignment.Success && map.TryGetValue(assignment.Groups[1].Value, out var member) && member.Kind != StandardMemberKind.Children)
                {
                    var value = RewriteInitializers(arg.Substring(assignment.Length).Trim(), depth + 1);
                    moved.Append(variable).Append('.').Append(Access).Append(member.Name).Append(" = ").Append(value).Append("; ");
                }
                else
                {
                    kept.Add(RewriteInitializers(arg, depth + 1));
                }
            }

            if (moved.Length == 0) continue;
            var created = kept.Count == 0 ? "new " + owner + "()" : "new " + owner + " { " + string.Join(", ", kept) + " }";
            builder.Append(code, at, match.Index - at);
            builder.Append("StandardCustomFieldAccess.Init(").Append(created).Append(", ").Append(variable).Append(" => { ").Append(moved).Append("})");
            at = close + 1;
        }

        return builder.Append(code, at, code.Length - at).ToString();
    }

    private static int FindOpen(string text, int close)
    {
        var depth = 0;
        for (var i = close; i >= 0; i--)
        {
            var c = text[i];
            if (c is ')' or ']' or '}') depth++;
            else if (c is '(' or '[' or '{' && --depth == 0) return i;
        }

        return -1;
    }

    private static int IdentStart(string text, int end)
    {
        var i = end;
        while (i >= 0 && (SourceScanner.IsIdent(text[i]) || text[i] == '@')) i--;
        return i + 1;
    }

    private static int ReceiverStart(string text, int end)
    {
        var i = end;
        while (i >= 0)
        {
            var c = text[i];
            if (c is ')' or ']' or '}')
            {
                var open = FindOpen(text, i);
                if (open < 0) return i;
                var before = SourceScanner.PrevNonSpace(text, open - 1);
                if (c == '}')
                {
                    var head = Regex.Match(text.Substring(Math.Max(0, open - 200), open - Math.Max(0, open - 200)), @"\bnew\s+[\w\.<>]+\s*(?:\(\s*\))?\s*$");
                    return head.Success ? Math.Max(0, open - 200) + head.Index : open;
                }

                if (before >= 0 && text[before] == '>' && c == '(')
                {
                    var generic = text.LastIndexOf('<', before);
                    if (generic > 0 && SourceScanner.IsIdent(text[generic - 1]))
                    {
                        i = generic - 1;
                        continue;
                    }
                }

                if (before >= 0 && (SourceScanner.IsIdent(text[before]) || text[before] is ')' or ']'))
                {
                    var word = SourceScanner.IsIdent(text[before]) ? text.Substring(IdentStart(text, before), before - IdentStart(text, before) + 1) : null;
                    if (word != null && (Keywords.Contains(word) || word is "if" or "while" or "foreach" or "switch" or "catch"))
                    {
                        return open;
                    }

                    i = before;
                    continue;
                }

                return open;
            }

            if (!SourceScanner.IsIdent(c)) return i;
            var start = IdentStart(text, i);
            var prior = SourceScanner.PrevNonSpace(text, start - 1);
            if (prior >= 0 && text[prior] == '.')
            {
                prior = SourceScanner.PrevNonSpace(text, prior - 1);
                if (prior >= 0 && text[prior] == '?') prior = SourceScanner.PrevNonSpace(text, prior - 1);
                i = prior;
                continue;
            }

            if (prior >= 2 && text.Substring(Math.Max(0, prior - 2), Math.Min(3, prior + 1)) == "new" && (prior < 3 || !SourceScanner.IsIdent(text[prior - 3])))
            {
                return prior - 2;
            }

            return start;
        }

        return 0;
    }

    private static string Simple(string type)
    {
        var dot = type.LastIndexOf('.');
        return dot < 0 || type.Contains('<') ? type : type.Substring(dot + 1);
    }

    private string Normalize(string type)
    {
        if (type == null) return null;
        type = type.Trim();
        if (type.StartsWith("Apex.SObjects.", StringComparison.Ordinal)) type = type.Substring(14);
        if (type.StartsWith("Apex.System.", StringComparison.Ordinal)) type = type.Substring(12);
        return customTypes.TryGetValue(type, out var custom) ? custom : type;
    }

    private static string Element(string type)
    {
        var match = Regex.Match(type ?? string.Empty, @"^(?:List|Set)<(.+)>$");
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static string MapValue(string type)
    {
        var match = Regex.Match(type ?? string.Empty, @"^Map<(.+)>$");
        if (!match.Success) return null;
        var args = SourceScanner.SplitArgs(match.Groups[1].Value, true);
        return args.Count == 2 ? args[1] : null;
    }

    private string Lookup(string name, List<(int Index, string Name, string Type)> scope, int at)
    {
        string first = null, last = null;
        foreach (var item in scope)
        {
            if (item.Name != name) continue;
            first ??= item.Type;
            if (item.Index <= at) last = item.Type;
        }

        return Normalize(last ?? first ?? (globals.TryGetValue(name, out var global) ? global : null));
    }

    private string Infer(string expr, List<(int Index, string Name, string Type)> scope, int at)
    {
        expr = expr.Trim();
        if (expr.Length == 0) return null;
        string type;
        var i = 0;
        var created = Regex.Match(expr, @"^new\s+(" + TypePattern + @")\s*");
        if (created.Success)
        {
            type = Normalize(created.Groups[1].Value);
            i = created.Length;
            while (i < expr.Length && expr[i] is '(' or '{')
            {
                var close = SourceScanner.FindClose(expr, i);
                if (close < 0) return null;
                i = SourceScanner.NextNonSpace(expr, close + 1);
            }
        }
        else if (expr[0] == '(')
        {
            var close = SourceScanner.FindClose(expr, 0);
            if (close < 0) return null;
            var inner = expr.Substring(1, close - 1).Trim();
            var cast = Regex.Match(inner, @"^\(\s*(" + TypePattern + @")\s*\)\s*[\w(]");
            type = cast.Success ? Normalize(cast.Groups[1].Value) : Infer(inner, scope, at);
            i = close + 1;
        }
        else
        {
            var (name, call, generic, next) = Segment(expr, 0);
            if (name == null) return null;
            i = next;
            if (name == "this") type = "this";
            else if (name == "Soql" && !call) type = "Soql";
            else if (call) type = current != null && current.TryGetValue(name + "()", out var local) ? Normalize(local) : Lookup(name + "()", scope, at);
            else type = Lookup(name, scope, at) ?? (classes.ContainsKey(name) ? name : null);
        }

        while (type != null)
        {
            i = SourceScanner.NextNonSpace(expr, i);
            if (i >= expr.Length) return type;
            if (expr[i] == '[')
            {
                var close = SourceScanner.FindClose(expr, i);
                if (close < 0) return null;
                type = Normalize(Element(type));
                i = close + 1;
                continue;
            }

            if (expr[i] == '?') i++;
            if (i >= expr.Length || expr[i] != '.') return null;
            var (name, call, generic, next) = Segment(expr, SourceScanner.NextNonSpace(expr, i + 1));
            if (name == null) return null;
            i = next;
            type = Normalize(Step(type, name, call, generic, scope, at));
        }

        return null;
    }

    private string Step(string type, string name, bool call, string generic, List<(int Index, string Name, string Type)> scope, int at)
    {
        if (type == "this") return Lookup(call ? name + "()" : name, scope, at);
        if (type == "Soql") return name == "queryOne" ? generic : name == "query" && generic != null ? "List<" + generic + ">" : null;
        if (classes.TryGetValue(Simple(type), out var map))
        {
            if (map.TryGetValue(call ? name + "()" : name, out var found)) return found;
            return classes.ContainsKey(name) ? name : globals.TryGetValue(call ? name + "()" : name, out var inherited) ? inherited : null;
        }

        if (call)
        {
            if (name == "clone") return type;
            if (name == "get") return Element(type) ?? MapValue(type);
            if (name is "remove") return Element(type);
            if (name == "values" && MapValue(type) is { } value) return "List<" + value + ">";
            return null;
        }

        if (members.TryGetValue(type, out var own) && own.TryGetValue(name, out var member))
        {
            return member.Kind == StandardMemberKind.Parent ? member.Target : member.Kind == StandardMemberKind.Children ? member.Type : null;
        }

        if (type == "SObject")
        {
            if (shared.TryGetValue(name, out var any))
            {
                return any.Kind == StandardMemberKind.Parent ? any.Target : any.Kind == StandardMemberKind.Children ? any.Type : null;
            }

            return "SObject";
        }

        if (StandardSchema.Canonical(type) != null)
        {
            return name switch
            {
                "Contacts" when type == "Account" => "List<Contact>",
                "Opportunities" when type == "Account" => "List<Opportunity>",
                "Tasks" when type == "Account" => "List<Task>",
                "Owner" => "User",
                "What" or "Who" => "SObject",
                _ => StandardSchema.Parent(type, name)
            };
        }

        return null;
    }

    private static (string Name, bool Call, string Generic, int Next) Segment(string expr, int i)
    {
        var start = i;
        while (i < expr.Length && (SourceScanner.IsIdent(expr[i]) || expr[i] == '@')) i++;
        if (i == start) return (null, false, null, i);
        var name = expr.Substring(start, i - start);
        string generic = null;
        if (i < expr.Length && expr[i] == '<')
        {
            var close = expr.IndexOf('>', i);
            if (close < 0) return (null, false, null, i);
            generic = expr.Substring(i + 1, close - i - 1);
            i = close + 1;
        }

        var open = SourceScanner.NextNonSpace(expr, i);
        if (open < expr.Length && expr[open] == '(')
        {
            var close = SourceScanner.FindClose(expr, open);
            return close < 0 ? (null, false, null, i) : (name, true, generic, close + 1);
        }

        return (name, false, generic, i);
    }
}
