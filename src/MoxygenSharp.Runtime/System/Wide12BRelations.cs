using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class Wide7BCompat
{
    private const string Advice = " If you are attempting to use a custom relationship, be sure to append the '__r' after the custom relationship name. Please reference your WSDL or the describe call for the appropriate names.";
    private static readonly Regex Join = new(@"(?<![\w.:])(?<left>[A-Za-z_]\w*)\s+(?:NOT\s+)?IN\s*\(\s*SELECT\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ChildAggregate = new(@"^(?:COUNT|COUNT_DISTINCT|SUM|AVG|MIN|MAX)\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly HashSet<string> Core = new(("Account Contact Lead Opportunity Case Campaign").Split(' '), StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<(int Start, SoqlCompat.Shape Shape, string Body)> Inners(string text)
    {
        var masked = DataCompatRuntime.Mask(text);
        for (var m = Inner.Match(masked); m.Success;)
        {
            var end = SoqlCompat.Close(masked, m.Index);
            if (end < 0) yield break;
            var body = text.Substring(m.Index + 1, end - m.Index - 1);
            if (SoqlCompat.Parse(body) is { } shape) yield return (m.Index, shape, body);
            m = Inner.Match(masked, end);
        }
    }

    // Rejects relationship queries that dynamic SOQL cannot run.
    private static void CheckRelations(string target, SoqlCompat.Shape shape)
    {
        if (shape.Alias != null) return;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (shape.Select.Contains('('))
            foreach (var (_, sub, _) in Inners(shape.Select))
            {
                var name = SoqlCompat.Child(target, sub.From)?.getRelationshipName();
                if (name == null) continue;
                if (!seen.Add(name)) throw new QueryException("Cannot follow the same aggregate relationship twice: " + name);
                if (SoqlCompat.Split(sub.Select).Any(i => ChildAggregate.IsMatch(i))) throw new QueryException("only root queries support aggregate expressions");
            }

        if (Core.Contains(target) && shape.Select.Contains('.'))
            foreach (var item in SoqlCompat.Split(shape.Select))
            {
                var parts = item.Split('.');
                if (parts.Length != 2 || !Plain.IsMatch(parts[0]) || !Plain.IsMatch(parts[1]) || parts[1].Contains("__") || SoqlCompat.Same(parts[0], target)) continue;
                var refs = SoqlCompat.Relationship(target, parts[0])?.getReferenceTo();
                if (refs?.Count != 1 || !Core.Contains(refs[0].ToString())) continue;
                var parent = refs[0].ToString();
                var f = parts[1];
                if (SoqlCompat.Field(parent, f) != null || Common.Contains(f) || StandardCatalog.Get(parent)?.Find(f) != null || OrgACompat.Find(parent, f) != null || StandardFieldDescribe.Find(parent, f) != null) continue;
                if (CorpusApiRuntime.All(parent).Take(50).Any(r => r.isSet(f))) continue;
                throw new QueryException($"No such column '{f}' on entity '{parent}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.");
            }

        if (shape.Get("WHERE") is not { } where || where.IndexOf("select", StringComparison.OrdinalIgnoreCase) < 0) return;
        var masked = DataCompatRuntime.Mask(where);
        foreach (var (start, sub, _) in Inners(where))
        {
            var join = Join.Matches(masked).Cast<Match>().FirstOrDefault(j => j.Index + j.Length > start && j.Index < start);
            if (join == null) continue;
            if (sub.Select.Contains(',')) throw new QueryException("unexpected token: ','");
            if (sub.Has("LIMIT")) throw new QueryException("missing value at 'LIMIT'");
            if (sub.Get("WHERE") is { } nested && Join.IsMatch(DataCompatRuntime.Mask(nested))) throw new QueryException("Nesting of semi join sub-selects is not supported");
            if (!Plain.IsMatch(sub.Select) || !Core.Contains(sub.From) || !Core.Contains(target)) continue;
            var field = SoqlCompat.Field(sub.From, sub.Select);
            if (field == null) continue;
            var type = field.getType();
            if (type is DisplayType.STRING or DisplayType.PICKLIST or DisplayType.BOOLEAN or DisplayType.DATE or DisplayType.DATETIME or DisplayType.INTEGER or DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.EMAIL or DisplayType.PHONE)
                throw new QueryException($"semi join sub selects can only query id fields, cannot use: '{sub.Select}'");
            var left = join.Groups["left"].Value;
            var a = Points(target, SoqlCompat.Field(target, left));
            var b = Points(sub.From, field);
            if (a != null && b != null && !SoqlCompat.Same(a, b) && (Core.Contains(a) || a == "User") && (Core.Contains(b) || b == "User"))
                throw new QueryException($"The selected field '{sub.Select}' in the subquery and the left operand field in the where expression in the outer query '{left}' should point to the same object type");
        }
    }

    private static string Points(string owner, DescribeFieldResult field) =>
        field == null ? null : field.getType() == DisplayType.ID ? owner
        : field.getType() == DisplayType.REFERENCE && field.getReferenceTo() is { Count: 1 } refs ? refs[0].ToString() : null;

    // Restates the engine's complaint about an unknown relationship in the platform's words.
    internal static string RelationError(string soql, string message)
    {
        const string prefix = "Invalid relationship name: ";
        if (Lenient || soql == null || message == null || !message.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var name = message.Substring(prefix.Length).Trim();
        if (!Plain.IsMatch(name)) return null;
        var masked = DataCompatRuntime.Mask(soql);
        var child = Regex.Match(masked, @"\(\s*SELECT\b[^()]*?\bFROM\s+(" + name + @")\b", RegexOptions.IgnoreCase);
        if (child.Success) return $"Didn't understand relationship '{child.Groups[1].Value}' in FROM part of query call." + Advice;
        var path = Regex.Match(masked, @"(?<![\w:])(" + name + @")\.", RegexOptions.IgnoreCase);
        return path.Success ? $"Didn't understand relationship '{path.Groups[1].Value}' in field path." + Advice : null;
    }
}
