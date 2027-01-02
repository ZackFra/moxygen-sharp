using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide9CCompat
{
    private static readonly Regex TriggerRow = new(@"(?<![\w.])Trigger\.(?:(?:newMap|oldMap)\.get(?=\()|(?:@new|old)(?:\.get(?=\()|(?=\[)))", RegexOptions.Compiled);
    private static readonly Regex Member = new(@"\G\.(\w+)\b(?!\s*\()", RegexOptions.Compiled);

    // System.Label.get and Label.translationExists take two or three arguments.
    // A single argument belongs to a user value named label, such as a Map.
    public static bool IsUserLabel(string masked, Match call)
    {
        if (call.Value.StartsWith("System", StringComparison.OrdinalIgnoreCase)) return false;
        var open = masked.IndexOf('(', call.Index + call.Length);
        var close = open < 0 ? -1 : SourceScanner.FindClose(masked, open);
        return close > open && SourceScanner.SplitArgs(masked.Substring(open + 1, close - open - 1), false).Count < 2;
    }

    // Fields read from a dynamic trigger row bind by exact name, so spell them canonically.
    public static void Apply(IEnumerable<TranspileResult> results, IEnumerable<TriggerSource> triggers, string ns)
    {
        if (ns == "Moxygen") return;
        var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in triggers)
            if (StandardSchema.Canonical(t.SObjectName) is { } owner) owners[t.Name] = owner;
        if (owners.Count == 0) return;
        foreach (var r in results)
        {
            if (!r.Success || !r.SourcePath.EndsWith(".trigger", StringComparison.OrdinalIgnoreCase)) continue;
            if (!owners.TryGetValue(Path.GetFileNameWithoutExtension(r.SourcePath), out var owner) || !File.Exists(r.OutputPath)) continue;
            var code = File.ReadAllText(r.OutputPath);
            if (!code.Contains("Trigger.")) continue;
            var masked = SourceScanner.Mask(code, true);
            var edits = new List<(int, int, string)>();
            foreach (Match m in TriggerRow.Matches(masked))
            {
                var close = SourceScanner.FindClose(masked, m.Index + m.Length);
                if (close < 0) continue;
                var member = Member.Match(masked, close + 1);
                if (!member.Success) continue;
                var name = member.Groups[1];
                if (StandardSchema.MemberName(owner, name.Value) is { } canonical && canonical != name.Value)
                    edits.Add((name.Index, name.Length, canonical));
            }
            if (edits.Count > 0) File.WriteAllText(r.OutputPath, SourceScanner.Apply(code, edits));
        }
    }

    // The engine compares equality as text; numbers such as 100 and 100.00 are equal in SOQL.
    public static string Engine(string apex)
    {
        var negate = apex.Contains("class InequalityHandler ");
        if (!negate && !apex.Contains("class EqualityHandler ")) return apex;
        return apex.Replace("return (String.valueOf(sObjectFieldValue)",
            $"if (Wide9CCompat.ComparesNumbers(sObjectFieldValue, fieldValue)) {{ return {(negate ? "!" : "")}Wide9CCompat.NumericEquals(sObjectFieldValue, fieldValue); }}\n        return (String.valueOf(sObjectFieldValue)");
    }
}

internal static partial class StandardSchema
{
    private static readonly Dictionary<string, string> Members = new(StringComparer.OrdinalIgnoreCase);

    private static void Remember(string owner, string name)
    {
        if (name != null) Members.TryAdd(owner + "." + name, name);
    }

    public static string MemberName(string owner, string name) =>
        Members.TryGetValue(owner + "." + name, out var found) || Members.TryGetValue("*." + name, out found) ? found : null;
}
