using System.Text.RegularExpressions;
using Apex.System;
using AccessLevel = Apex.System.System.AccessLevel;

namespace Apex.ApexSharp;

// Syntax and limit checks for SOSL passed as a string.
public static partial class Sosl
{
    private static readonly HashSet<string> WithClauses = new(StringComparer.OrdinalIgnoreCase)
        { "DATA", "DIVISION", "SNIPPET", "NETWORK", "PricebookId", "METADATA", "SPELL_CORRECTION", "HIGHLIGHT", "CLIENTSOURCE", "SEARCH_CONTEXT", "INTENT", "PREDEFINED", "SKIP_FAILED_ENTITIES", "USER_MODE", "SYSTEM_MODE" };

    internal static string Checked(string sosl)
    {
        Wide9MCompat.Arg(sosl, 1);
        const string missing = "Entities should be explictly specified in SOSL call in Apex";
        if (string.IsNullOrWhiteSpace(sosl)) throw new QueryException(missing);
        var word = Regex.Match(sosl, @"^\s*(\w+)").Groups[1].Value;
        if (word.Length > 0 && !SoqlCompat.Same(word, "FIND")) throw new QueryException("unexpected token: " + word);
        var head = Head.Match(sosl);
        if (!head.Success)
        {
            var bare = Regex.Match(sosl, @"^\s*FIND\s+(\w+)", RegexOptions.IgnoreCase);
            if (bare.Success) throw new QueryException($"expecting a string literal, found '{bare.Groups[1].Value}'");
            return sosl;
        }

        var masked = DataCompatRuntime.Mask(sosl.Substring(head.Length));
        var rest = SoqlCompat.Flat(masked);
        var at = ReturningAt.Match(rest);
        if (!at.Success) throw new QueryException(missing);
        var before = rest.Substring(0, at.Index);
        if (Regex.IsMatch(before, @"\bWITH\b", RegexOptions.IgnoreCase)) throw new QueryException($"unexpected token: '{at.Value}'");
        var group = Regex.Match(before, @"^\s*IN\s+(\w+)\s+FIELDS\b", RegexOptions.IgnoreCase);
        if (group.Success && !Scope.IsMatch(group.Value)) throw new SearchException("Invalid IN fields group: " + group.Groups[1].Value);

        var returning = rest.Substring(at.Index + at.Length).Trim();
        if (returning.Length == 0) throw new QueryException("unexpected token: '<EOF>'");
        var tail = Regex.Match(returning, @"\b(WITH|UPDATE)\s+\w", RegexOptions.IgnoreCase);
        var written = masked.Substring(at.Index + at.Length).Trim();
        var specs = SoqlCompat.Split(OverallLimit.Replace(tail.Success ? written.Substring(0, tail.Index).Trim() : written, ""));
        foreach (var spec in specs)
        {
            var m = Spec.Match(spec);
            if (!m.Success) continue;
            var body = m.Groups["body"].Value;
            W23BCheckSearchBody(body);
            if (Regex.IsMatch(body, @"\bCOUNT\s*\(\s*\)", RegexOptions.IgnoreCase)) throw new QueryException("unexpected token: ')'");
            var swapped = Regex.Match(body, @"\bOFFSET\s+\S+\s+(LIMIT)\b", RegexOptions.IgnoreCase);
            if (swapped.Success) throw new QueryException($"expecting a right parentheses, found '{swapped.Groups[1].Value}'");
            if (Regex.Match(body, @"\bLIMIT\s+(\d+)", RegexOptions.IgnoreCase) is { Success: true } cap && long.TryParse(cap.Groups[1].Value, out var n) && n > 2000)
                throw new QueryException("Maximum entity limit is 2000");
        }
        if (OverallLimit.Match(returning) is { Success: true } all && long.TryParse(all.Groups[1].Value, out var total) && total > 2000)
            throw new QueryException("maximum limit of search results is 2000");
        if (!tail.Success) return sosl;
        var after = returning.Substring(tail.Index);
        foreach (Match w in Regex.Matches(after, @"\bWITH\s+(\w+)", RegexOptions.IgnoreCase))
            if (!WithClauses.Contains(w.Groups[1].Value)) throw new QueryException($"Invalid WITH {w.Groups[1].Value} clause");
        if (Regex.Match(after, @"\bUPDATE\s+(TRACKING|VIEWSTAT)\b", RegexOptions.IgnoreCase) is { Success: true } u &&
            specs.Any(s => !Regex.IsMatch(s, @"^\s*(\w*(__kav|__ka)|KnowledgeArticle\w*)\b", RegexOptions.IgnoreCase)))
            throw new QueryException($"Only KnowledgeArticle and KnowledgeArticleVersion support UPDATE {u.Groups[1].Value.ToUpperInvariant()}.");
        return sosl;
    }

    internal static AccessLevel Level(string sosl, AccessLevel? level)
    {
        Wide9MCompat.Arg(sosl, 1);
        return level ?? throw new NullPointerException("Argument 2 cannot be null");
    }

    private static void Distinct(Apex.System.List<string> specs)
    {
        if (specs.Count < 2) return;
        // The last clause for an object wins, in the place of the first.
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < specs.Count; i++)
        {
            if (Spec.Match(specs[i]) is not { Success: true } m) continue;
            if (seen.TryGetValue(m.Groups["obj"].Value, out var at)) { specs[at] = specs[i]; specs.RemoveAt(i--); }
            else seen[m.Groups["obj"].Value] = i;
        }
    }
}
