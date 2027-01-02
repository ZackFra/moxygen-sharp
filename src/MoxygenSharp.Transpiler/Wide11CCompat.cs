using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide11CCompat
{
    private static readonly Regex Query = new(@"\[\s*SELECT\b[^\[\]]*\]", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex From = new(@"\bFROM\s+(\w+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // A bare field in the WHERE clause of an inline query belongs to the queried object alone
    // when that object declares it.
    internal static bool OwnedElsewhere(string text, int at, string field, CustomObject custom, Dictionary<string, CustomObject> schema)
    {
        if (custom.DescribeMetadata == null) return false;
        var open = text.LastIndexOf('[', at);
        if (open < 0 || text.IndexOf(']', open, at - open) >= 0) return false;
        var before = text.AsSpan(0, at).TrimEnd();
        if (before.Length == 0 || before[^1] is '.' or ':') return false;
        var query = Query.Match(text, open);
        if (!query.Success || query.Index != open) return false;
        var body = query.Value;
        if (Regex.IsMatch(body, @"\(\s*SELECT\b", RegexOptions.IgnoreCase)) return false;
        var from = From.Match(body);
        if (!from.Success || open + from.Index > at) return false;
        var owner = from.Groups[1].Value;
        return !string.Equals(owner, custom.Name, StringComparison.OrdinalIgnoreCase) && schema.TryGetValue(owner, out var other)
            && other.Fields.Any(f => f.DescribeMetadata != null && string.Equals(f.Name, field, StringComparison.OrdinalIgnoreCase));
    }

    private static readonly Regex Now = new(@"(?<![\w.:])(?:(?:global::)?Apex\.System\.)?(?:Datetime|System)\.now\(\s*\)", RegexOptions.Compiled);

    // Apex code reads the clock with millisecond precision; the runtime keeps whole seconds.
    internal static void UsePreciseClock(string dir, string ns)
    {
        if (ns == "Moxygen") return;
        foreach (var file in Directory.GetFiles(dir, "*.cs"))
        {
            var code = File.ReadAllText(file);
            if (!Now.IsMatch(code)) continue;
            var edits = Now.Matches(SourceScanner.Mask(code, true)).Select(m => (m.Index, m.Length, "global::Apex.System.Wide11CClock.Now()")).ToList();
            if (edits.Count > 0) File.WriteAllText(file, SourceScanner.Apply(code, edits));
        }
    }
}
