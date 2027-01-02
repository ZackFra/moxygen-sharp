using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Routes catalog fields that a built-in sObject class lacks through MoxygenCatalog().
internal sealed partial class StandardFieldRewriter
{
    private string Access = "MoxygenFields().";
    private bool strict;

    public static void RewriteCatalogFields(IReadOnlyList<CustomObject> customObjects, IEnumerable<TranspileResult> results)
    {
        var members = new Dictionary<string, Dictionary<string, StandardMember>>(StringComparer.Ordinal);
        var shared = new Dictionary<string, StandardMember>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in CatalogSchemaSupport.All.Where(o => o.Builtin ? o.Members.Count > 0 : o.SelfNamed != null))
        {
            var map = members[o.Clr] = new Dictionary<string, StandardMember>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in o.Builtin ? o.Members.Values.AsEnumerable() : new[] { o.SelfNamed })
            {
                var sm = map[m.Name] = new StandardMember(m.Name, m.Kind, m.Clr) { Target = m.Target };
                shared.TryAdd(m.Name, sm);
            }
        }
        if (members.Count == 0) return;
        LoadStandard();
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in customObjects) known[c.Name] = c.Name;
        var rewriter = new StandardFieldRewriter(members, shared, new(StringComparer.OrdinalIgnoreCase), known) { Access = "MoxygenCatalog().", strict = true };
        foreach (var pair in StandardRels) rewriter.rels[pair.Key] = new Dictionary<string, Rel>(pair.Value, StringComparer.OrdinalIgnoreCase);
        rewriter.AddCatalogRels();
        var pattern = new Regex(@"(?<![\w])(?:" + string.Join("|", shared.Keys) + @")\b", RegexOptions.IgnoreCase);
        var sources = results.Where(r => r.Success).Select(r => r.OutputPath).Distinct().ToDictionary(f => f, File.ReadAllText);
        var hits = sources.Where(s => pattern.IsMatch(s.Value)).ToList();
        if (hits.Count == 0) return;
        foreach (var code in sources.Values) rewriter.Index(SourceScanner.Mask(code, true));
        foreach (var (file, code) in hits)
        {
            var masked = SourceScanner.Mask(code, true);
            rewriter.current = rewriter.classes.GetValueOrDefault(ClassPattern.Match(masked).Groups[1].Value);
            var scope = new List<(int Index, string Name, string Type)>();
            foreach (Match match in Declaration.Matches(masked))
                if (!Keywords.Contains(match.Groups[1].Value)) scope.Add((match.Index, match.Groups[2].Value, match.Groups[1].Value));
            var edits = new List<(int Start, int Length, string Replacement)>();
            foreach (Match match in RelAccess.Matches(masked))
            {
                var name = match.Groups[2];
                if (!shared.ContainsKey(name.Value)) continue;
                var end = SourceScanner.PrevNonSpace(masked, match.Index - 1);
                if (end < 0) continue;
                var start = ReceiverStart(masked, end);
                var receiver = masked.Substring(start, end - start + 1);
                var type = rewriter.InferCatalog(receiver, scope, match.Index);
                if (type == null || rewriter.classes.ContainsKey(type) || !members.TryGetValue(type, out var map) || !map.TryGetValue(name.Value, out var member)) continue;
                edits.Add((name.Index, name.Length, rewriter.Access + member.Name));
            }
            var updated = rewriter.RewriteInitializers(ApplyEdits(code, edits), 0);
            if (updated != code) File.WriteAllText(file, updated);
        }
    }

    private string InferCatalog(string receiver, List<(int Index, string Name, string Type)> scope, int at)
    {
        var type = InferRel(receiver, scope, at) ?? Infer(receiver, scope, at);
        return type;
    }

    private void AddCatalogRels()
    {
        foreach (var o in CatalogSchemaSupport.All)
            foreach (var m in o.Members.Values)
                if (m.Kind != StandardMemberKind.Field && m.Target != "SObject")
                    Bucket(rels, o.Clr, StringComparer.OrdinalIgnoreCase).TryAdd(m.Name, new Rel(m.Name, m.Target, m.Kind == StandardMemberKind.Children));
    }
}
