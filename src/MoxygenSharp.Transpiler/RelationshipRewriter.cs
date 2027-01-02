using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Gives relationship access in transpiled Apex its concrete type where the
// runtime classes expose SObject or have no member at all.
internal sealed partial class StandardFieldRewriter
{
    private sealed record Rel(string Name, string Target, bool Children);

    private static readonly Dictionary<string, Dictionary<string, Rel>> StandardRels = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Dictionary<string, string>> Declared = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> BaseMembers = new(StringComparer.Ordinal)
    {
        "Id", "id", "ID", "IsDeleted", "CreatedDate", "LastModifiedDate", "OwnerId", "RecordTypeId", "Owner", "RecordType",
        "Name", "FirstName", "LastName", "Type", "Subject", "Status", "Email", "Phone", "Channel", "Description",
        "CreatedById", "LastModifiedById", "SystemModstamp", "CreatedBy", "LastModifiedBy", "ApiName", "ReplayId", "EventUuid"
    };
    private static readonly HashSet<string> CommonRels = new(StringComparer.OrdinalIgnoreCase) { "CreatedBy", "LastModifiedBy", "RecordType" };
    private static readonly Regex RelAccess = new(@"(\??)\s*\.\s*([A-Za-z]\w*)\b(?!\s*[(<])", RegexOptions.Compiled);
    private static readonly Regex NextAccess = new(@"\G\s*\??\s*\.\s*([A-Za-z]\w*)\b(\s*\()?", RegexOptions.Compiled);
    private static readonly Regex AssignNext = new(@"\G\s*=(?![=>])", RegexOptions.Compiled);

    private readonly Dictionary<string, Dictionary<string, Rel>> rels = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<string>> customFields = new(StringComparer.OrdinalIgnoreCase);
    private Regex relPattern;

    private static string Resource(string name)
    {
        var assembly = typeof(StandardFieldRewriter).Assembly;
        var key = name.EndsWith(".source") ? name : assembly.GetManifestResourceNames().First(n => n.Replace('\\', '/') == "RtSrc." + name);
        using var stream = assembly.GetManifestResourceStream(key);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static Dictionary<string, T> Bucket<T>(Dictionary<string, Dictionary<string, T>> map, string key, StringComparer comparer)
    {
        if (!map.TryGetValue(key, out var bucket)) map[key] = bucket = new Dictionary<string, T>(comparer);
        return bucket;
    }

    private static void LoadStandard()
    {
        if (Declared.Count > 0) return;
        var objects = string.Join("\n", new[] { "SObjects/StandardObjects", "SObjects/SecurityObjects", "SObjects/NameExtras", "SObjects/GeneratedObjects" }.Select(Resource))
            + "\n" + Resource("System/MergeTriggers").Split("namespace Apex.System")[0]
            + "\n" + Resource("System/Wide6CCompat").Split("namespace Apex.System")[0];
        var heads = Regex.Matches(objects, @"public (?:partial )?class (\w+)").Cast<Match>().ToList();
        for (var i = 0; i < heads.Count; i++)
        {
            var end = i + 1 < heads.Count ? heads[i + 1].Index : objects.Length;
            var body = objects.Substring(heads[i].Index, end - heads[i].Index);
            var members = Bucket(Declared, heads[i].Groups[1].Value, StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(body, @"public (?:new )?(?!static|class|partial)([\w.<>?]+) (\w+)")) members[m.Groups[2].Value] = m.Groups[1].Value;
        }

        var schema = Resource("SchemaCatalog.source") + CorpusApiSupport.GeneratedSchemaSource();
        foreach (Match m in Regex.Matches(schema, @"Field\((?:""(\w+)""|objectName), ""\w+"", DisplayType\.REFERENCE, ""(\w+)"", ""(\w+)"""))
        {
            var rel = m.Groups[2].Value;
            if (CommonRels.Contains(rel) || !Declared.ContainsKey(m.Groups[3].Value)) continue;
            var owners = m.Groups[1].Success ? new[] { m.Groups[1].Value } : rel == "Account" ? new[] { "Task", "Event" } : Array.Empty<string>();
            foreach (var owner in owners) Bucket(StandardRels, owner, StringComparer.OrdinalIgnoreCase).TryAdd(rel, new Rel(rel, m.Groups[3].Value, false));
        }
        foreach (Match m in Regex.Matches(schema, @"RegisterStandard\(""(\w+)"", ""\w+"", \w+\(\), (\w+)\(\)\)"))
        {
            var body = Regex.Match(schema, @"\b" + m.Groups[2].Value + @"\(\) => new\[\]\s*\{(.*?)\};", RegexOptions.Singleline);
            foreach (Match c in Regex.Matches(body.Groups[1].Value, @"ChildRelationshipDef\(""(\w+)"", ""(\w+)"""))
            {
                if (Declared.ContainsKey(c.Groups[2].Value))
                    Bucket(StandardRels, m.Groups[1].Value, StringComparer.OrdinalIgnoreCase).TryAdd(c.Groups[1].Value, new Rel(c.Groups[1].Value, c.Groups[2].Value, true));
            }
        }
    }

    public static void RewriteRelationships(IReadOnlyList<CustomObject> customObjects, IReadOnlyList<CustomObject> extended, IEnumerable<TranspileResult> results)
    {
        LoadStandard();
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in customObjects) known[c.Name] = c.Name;
        var rewriter = new StandardFieldRewriter(new(), new(StringComparer.OrdinalIgnoreCase), new(StringComparer.OrdinalIgnoreCase), known);
        foreach (var pair in StandardRels) rewriter.rels[pair.Key] = new Dictionary<string, Rel>(pair.Value, StringComparer.OrdinalIgnoreCase);
        rewriter.AddCatalogRels();
        foreach (var owner in new[] { "Note", "Attachment" }) Bucket(rewriter.rels, owner, StringComparer.OrdinalIgnoreCase)["Parent"] = new Rel("Parent", "Name", false);

        string TypeOf(string reference)
        {
            var target = reference?.Trim();
            if (string.IsNullOrEmpty(target) || target.Contains(',')) return null;
            if (known.TryGetValue(target, out var custom)) return custom;
            var standard = StandardSchema.Canonical(target);
            return standard != null && (Declared.ContainsKey(standard) || CatalogSchemaSupport.IsGenerated(standard)) ? standard : null;
        }

        foreach (var owner in CustomObjectSupport.ChildOrder(customObjects.Concat(extended)))
        {
            var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            rewriter.customFields[owner.Name] = fields;
            foreach (var field in owner.Fields)
            {
                fields.Add(field.Name);
                var target = TypeOf(field.ReferenceTo);
                if (target == null || !field.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) continue;
                var parent = field.Name[..^3] + "__r";
                Bucket(rewriter.rels, owner.Name, StringComparer.OrdinalIgnoreCase).TryAdd(parent, new Rel(parent, target, false));
                if (string.IsNullOrWhiteSpace(field.RelationshipName)) continue;
                var child = field.RelationshipName.EndsWith("__r", StringComparison.OrdinalIgnoreCase) ? field.RelationshipName : field.RelationshipName + "__r";
                Bucket(rewriter.rels, target, StringComparer.OrdinalIgnoreCase).TryAdd(child, new Rel(child, owner.Name, true));
            }
        }

        var names = rewriter.rels.Values.SelectMany(r => r.Keys).Append("Owner").Distinct(StringComparer.OrdinalIgnoreCase);
        rewriter.relPattern = new Regex(@"\.\s*(?:" + string.Join("|", names) + @")\b", RegexOptions.IgnoreCase);

        var sources = results.Where(r => r.Success).Select(r => r.OutputPath).Distinct().ToDictionary(f => f, File.ReadAllText);
        var candidates = sources.ToList();
        if (candidates.Count == 0) return;
        foreach (var code in sources.Values) rewriter.Index(SourceScanner.Mask(code, true));
        foreach (var (file, code) in candidates)
        {
            var updated = rewriter.relPattern.IsMatch(code) ? rewriter.RewriteRelFile(code) : code;
            updated = rewriter.RewriteNullFieldReads(updated);
            updated = rewriter.InitLocals(updated);
            updated = rewriter.RewriteRelInitializers(updated, 0);
            if (updated != code) File.WriteAllText(file, updated);
        }
    }

    private static readonly Regex BareLocal = new(@"(?<=[;{}]\s*)(?<t>[A-Z]\w*)\s+@?\w+(?=\s*;)", RegexOptions.Compiled);

    // Apex locals start as null; C# requires definite assignment.
    private string InitLocals(string code)
    {
        if (!BareLocal.IsMatch(code)) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in BareLocal.Matches(masked))
        {
            if (!IsRecord(m.Groups["t"].Value)) continue;
            var depth = new Stack<int>();
            for (var i = 0; i < m.Index; i++)
            {
                if (masked[i] == '{') depth.Push(i);
                else if (masked[i] == '}' && depth.Count > 0) depth.Pop();
            }
            if (depth.Count == 0) continue;
            var brace = depth.Peek();
            var from = masked.LastIndexOfAny(new[] { ';', '{', '}' }, Math.Max(brace - 1, 0)) + 1;
            if (Regex.IsMatch(masked.Substring(from, brace - from), @"\b(class|struct|interface|record|enum)\b")) continue;
            edits.Add((m.Index + m.Length, 0, " = null"));
        }
        return SourceScanner.Apply(code, edits);
    }

    private bool IsRecord(string type) => type != null && !classes.ContainsKey(type) && (customTypes.ContainsKey(type) || CatalogSchemaSupport.IsGenerated(type) || (Declared.ContainsKey(type) && StandardSchema.Canonical(type) == type));

    private Rel FindRel(string type, string name)
    {
        if (!IsRecord(type)) return null;
        if (rels.TryGetValue(type, out var map) && map.TryGetValue(name, out var rel)) return rel;
        return string.Equals(name, "Owner", StringComparison.OrdinalIgnoreCase) ? new Rel("Owner", "User", false) : null;
    }

    private string DeclaredType(string type, string name) =>
        Declared.TryGetValue(type, out var map) && map.TryGetValue(name, out var declared) ? declared : CatalogSchemaSupport.ByClr(type) is { Builtin: false } o && o.Members.TryGetValue(name, out var m) ? m.Clr : null;

    private bool HasMember(string type, string name) =>
        BaseMembers.Contains(name) || DeclaredType(type, name) != null || (customFields.TryGetValue(type, out var f) && f.Contains(name));

    private string RewriteRelFile(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        current = classes.GetValueOrDefault(ClassPattern.Match(masked).Groups[1].Value);
        var scope = new List<(int Index, string Name, string Type)>();
        foreach (Match match in Declaration.Matches(masked))
        {
            if (!Keywords.Contains(match.Groups[1].Value)) scope.Add((match.Index, match.Groups[2].Value, match.Groups[1].Value));
        }

        // Each edit wraps [start, end) so nested receivers compose.
        var opens = new List<(int At, int End, string Text)>();
        var closes = new List<(int At, int Start, string Text)>();
        foreach (Match match in RelAccess.Matches(masked))
        {
            var name = match.Groups[2];
            var after = name.Index + name.Length;
            var next = NextAccess.Match(masked, after);
            var assign = AssignNext.Match(masked, after);
            var end = SourceScanner.PrevNonSpace(masked, match.Index - 1);
            if (end < 0) continue;
            var start = ReceiverStart(masked, end);
            var receiver = masked.Substring(start, end - start + 1);
            var type = InferRel(receiver, scope, match.Index);
            var rel = FindRel(type, name.Value);
            if (rel == null) continue;
            if (!rel.Children && next.Success && !next.Groups[2].Success && customFields.TryGetValue(rel.Target, out var targetFields)
                && targetFields.TryGetValue(next.Groups[1].Value, out var spelled) && spelled != next.Groups[1].Value && !BaseMembers.Contains(next.Groups[1].Value))
            {
                closes.Add((next.Groups[1].Index, next.Groups[1].Index, spelled));
                removed.Add((next.Groups[1].Index, next.Groups[1].Index + next.Groups[1].Length));
            }
            else if (!rel.Children && next.Success && !next.Groups[2].Success && StandardSpelling(rel.Target, next.Groups[1].Value) is { } fixedName)
            {
                var g = next.Groups[1];
                closes.Add((g.Index, g.Index, fixedName));
                removed.Add((g.Index, g.Index + g.Length));
                masked = masked.Substring(0, g.Index) + fixedName + masked.Substring(g.Index + g.Length);
                next = NextAccess.Match(masked, after);
            }
            var safe = match.Groups[1].Length > 0;
            var custom = rel.Name.EndsWith("__r", StringComparison.OrdinalIgnoreCase);
            var standardOwner = !customTypes.ContainsKey(type);
            var declared = rel.Name == "Owner" ? "SObject" : DeclaredType(type, rel.Name);

            if (assign.Success)
            {
                if (custom || rel.Children || safe || (declared != null && declared != "SObject")) continue;
                var stop = StatementEnd(masked, after + assign.Length);
                if (stop < 0) continue;
                opens.Add((start, stop, "RelationshipAccess.Assign("));
                closes.Add((end + 1, start, $", \"{rel.Name}\", "));
                closes.Add((stop, start - 1, ")"));
                removed.Add((end + 1, after + assign.Length));
                continue;
            }

            bool needed;
            if (custom)
            {
                // Custom members already have accessors; only untyped parents need help.
                needed = !rel.Children && !standardOwner && next.Success && !next.Groups[2].Success && NeedsTyping(rel.Target, next.Groups[1].Value);
            }
            else if (declared == null) needed = true;
            else if (declared == "SObject")
            {
                needed = next.Success
                    ? !next.Groups[2].Success && NeedsTyping(rel.Target, next.Groups[1].Value)
                    : AssignedTo(masked, start, after, rel.Target);
            }
            else needed = false;
            var through = !rel.Children && next.Success && ReadsThrough(masked, rel.Target, after);
            // A safe-navigated chain still reads null through a missing parent.
            if (safe && through && !needed && next.Value.TrimStart().StartsWith('?')) through = false;
            if (!needed)
            {
                if (!through) continue;
                opens.Add((start, after, declared == "SObject" || custom ? "RelationshipAccess.Through(" : $"RelationshipAccess.Through<{Qualify(rel.Target)}>("));
                closes.Add((after, start, ")"));
                continue;
            }

            var target = Qualify(rel.Target);
            var call = rel.Children ? $"RelationshipAccess.Children<{target}>(" : $"RelationshipAccess.{(through ? "Through" : "Parent")}<{target}>(";
            if (safe)
            {
                // Keep null propagation for the rest of the chain.
                opens.Add((start, after, ""));
                closes.Add((end + 1, start, $"?.{(rel.Children ? "MxChildren" : through ? "MxThrough" : "MxParent")}<{target}>(\"{rel.Name}\")"));
            }
            else
            {
                opens.Add((start, after, call));
                closes.Add((end + 1, start, $", \"{rel.Name}\")"));
            }
            removed.Add((end + 1, after));
        }

        if (opens.Count == 0 && closes.Count == 0) return code;
        var sb = new StringBuilder(code.Length + 64);
        var skipUntil = -1;
        for (var i = 0; i <= code.Length; i++)
        {
            foreach (var c in closes.Where(c => c.At == i).OrderByDescending(c => c.Start)) sb.Append(c.Text);
            foreach (var o in opens.Where(o => o.At == i).OrderByDescending(o => o.End)) sb.Append(o.Text);
            foreach (var r in removed) if (r.Start == i) skipUntil = Math.Max(skipUntil, r.End);
            if (i < code.Length && i >= skipUntil) sb.Append(code[i]);
        }
        removed.Clear();
        return sb.ToString();
    }

    private readonly List<(int Start, int End)> removed = new();
    private static readonly Regex WriteNext = new(@"\G\s*(?:=(?![=>])|[-+*/]=|\+\+|--)", RegexOptions.Compiled);

    // True when the chain after a parent relationship ends by reading a field.
    private bool ReadsThrough(string masked, string type, int at)
    {
        while (true)
        {
            var next = NextAccess.Match(masked, at);
            if (!next.Success || next.Groups[2].Success) return false;
            var member = next.Groups[1].Value;
            at = next.Index + next.Length;
            var rel = FindRel(type, member);
            if (rel != null)
            {
                if (rel.Children || next.Value.TrimStart().StartsWith('?')) return false;
                type = rel.Target;
                continue;
            }
            if (member is "IsDeleted" or "ApiName" or "MoxygenFields" or "MoxygenCatalog" or "CreatedBy" or "LastModifiedBy" or "RecordType") return false;
            if (!HasMember(type, member)) return false;
            var declared = DeclaredType(type, member);
            if (declared != null && (declared.StartsWith("List") || declared == "SObject" || IsRecord(declared) || declared is "bool" or "int" or "decimal" or "double")) return false;
            return !WriteNext.IsMatch(masked, at);
        }
    }

    private static string Qualify(string type) => "global::Apex.SObjects." + type;

    private bool NeedsTyping(string target, string member)
    {
        if (member is "MoxygenFields") return false;
        if (member is "MoxygenCatalog") return true;
        if (BaseMembers.Contains(member)) return false;
        return HasMember(target, member) || FindRel(target, member) != null;
    }

    // `Account a = c.Account;` needs the concrete type.
    private static bool AssignedTo(string masked, int start, int after, string target)
    {
        var next = SourceScanner.NextNonSpace(masked, after);
        if (next >= masked.Length || masked[next] != ';') return false;
        var from = masked.LastIndexOfAny(new[] { ';', '{', '}' }, Math.Max(start - 1, 0)) + 1;
        return Regex.IsMatch(masked.Substring(from, start - from), @"^\s*" + Regex.Escape(target) + @"\s+@?\w+\s*=\s*$");
    }

    private static int StatementEnd(string masked, int i)
    {
        for (; i < masked.Length; i++)
        {
            var c = masked[i];
            if (c == ';') return i;
            if (c is '(' or '[' or '{')
            {
                i = SourceScanner.FindClose(masked, i);
                if (i < 0) return -1;
            }
            else if (c is ')' or ']' or '}' or ',') return -1;
        }
        return -1;
    }

    private string InferRel(string expr, List<(int Index, string Name, string Type)> scope, int at)
    {
        expr = expr.Trim();
        if (expr.Length == 0) return null;
        string type;
        var i = 0;
        if (expr.StartsWith("new ", StringComparison.Ordinal)) return Infer(expr, scope, at);
        if (expr[0] == '(')
        {
            var close = SourceScanner.FindClose(expr, 0);
            if (close < 0) return null;
            var inner = expr.Substring(1, close - 1).Trim();
            var cast = Regex.Match(inner, @"^\(\s*(" + TypePattern + @")\s*\)\s*[\w(]");
            type = cast.Success ? Normalize(cast.Groups[1].Value) : InferRel(inner, scope, at);
            i = close + 1;
        }
        else
        {
            var (name, call, _, next) = Segment(expr, 0);
            if (name == null) return null;
            i = next;
            if (name == "this") type = "this";
            else if (name == "Soql" && !call) type = "Soql";
            else if (call) type = current != null && current.TryGetValue(name + "()", out var local) ? Normalize(local) : Lookup(name + "()", scope, at);
            else type = Lookup(name, scope, at);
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
            if (!call && IsRecord(type))
            {
                var rel = FindRel(type, name);
                if (rel != null) { type = rel.Children ? "List<" + rel.Target + ">" : rel.Target; continue; }
                if (name is "CreatedBy" or "LastModifiedBy") { type = "User"; continue; }
                if (name == "RecordType") { type = "RecordType"; continue; }
                return null;
            }
            if (type == "Soql" && name == "queryOneOrNull") { type = Normalize(generic); continue; }
            type = Normalize(Step(type, name, call, generic, scope, at));
        }
        return null;
    }

    // `new Contact(Account = new Account(...))` for standard relationships.
    private string RewriteRelInitializers(string code, int depth)
    {
        if (!code.Contains("new ", StringComparison.Ordinal)) return code;
        var masked = SourceScanner.Mask(code, true);
        var sb = new StringBuilder();
        var at = 0;
        foreach (Match match in Initializer.Matches(masked))
        {
            if (match.Index < at) continue;
            var owner = match.Groups[1].Value;
            if (!IsRecord(owner) || customTypes.ContainsKey(owner)) continue;
            var open = match.Index + match.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var kept = new List<string>();
            var moved = new StringBuilder();
            var variable = "__mxrel" + depth;
            foreach (var arg in SourceScanner.SplitArgs(code.Substring(open + 1, close - open - 1), true))
            {
                if (arg.Length == 0) continue;
                var assignment = Assignment.Match(arg);
                var rel = assignment.Success ? FindRel(owner, assignment.Groups[1].Value) : null;
                if (rel != null && !rel.Children && !rel.Name.EndsWith("__r") && DeclaredType(owner, rel.Name) is null or "SObject")
                    moved.Append($"{variable}.AssignParent(\"{rel.Name}\", {RewriteRelInitializers(arg.Substring(assignment.Length).Trim(), depth + 1)}); ");
                else kept.Add(arg);
            }
            if (moved.Length == 0) continue;
            var created = kept.Count == 0 ? "new " + owner + "()" : "new " + owner + " { " + string.Join(", ", kept) + " }";
            sb.Append(code, at, match.Index - at).Append("StandardCustomFieldAccess.Init(").Append(created).Append(", ").Append(variable).Append(" => { ").Append(moved).Append("})");
            at = close + 1;
        }
        return at == 0 ? code : sb.Append(code, at, code.Length - at).ToString();
    }
}
