using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static partial class LanguageCompatSupport
{
    private static readonly Regex ThisCall = new(@"(?<![\w.])this\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PlusStatement = new(@"(?<=[;{}]\s*)\+(?![+=])\s*(?=[A-Za-z_])", RegexOptions.Compiled);

    // Apex accepts `+ call();` as a statement and evaluates the call.
    private static string DropPlusStatements(string apex)
    {
        if (!PlusStatement.IsMatch(apex)) return apex;
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match x in PlusStatement.Matches(m))
        {
            var i = x.Index + x.Length;
            var called = false;
            while (i < m.Length)
            {
                if (SourceScanner.IsIdent(m[i]) || m[i] == '.' || char.IsWhiteSpace(m[i])) { called = called && char.IsWhiteSpace(m[i]); i++; continue; }
                if (m[i] != '(') break;
                var close = SourceScanner.FindClose(m, i);
                if (close < 0) break;
                called = true;
                i = close + 1;
            }
            if (called && i < m.Length && m[i] == ';') edits.Add((x.Index, 1, " "));
        }
        return Apply(apex, edits);
    }

    // Apex allows this(...) after the first statement of a constructor. Each constructor
    // body is then also available as a private method that the late call runs.
    private static string LowerLateChains(string apex)
    {
        if (!ThisCall.IsMatch(apex)) return apex;
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (var type in Scan(m, true).Where(t => t.Kind == "class"))
        {
            var ctors = type.Members.Where(c => c.IsMethod && c.Body >= 0 && string.IsNullOrEmpty(c.Type) &&
                string.Equals(c.Name, type.Name, StringComparison.OrdinalIgnoreCase)).ToList();
            List<int> Calls(Member c) => ThisCall.Matches(m.Substring(c.Body, c.BodyEnd - c.Body)).Select(x => c.Body + x.Index).ToList();
            if (!ctors.Any(c => Calls(c).Any(at => at != SourceScanner.NextNonSpace(m, c.Body + 1)))) continue;
            if (Regex.IsMatch(type.Header, @"\bextends\b", RegexOptions.IgnoreCase)) continue;
            if (type.Members.Any(f => !f.IsMethod && f.Has("final") && !f.Has("static"))) continue;
            const string init = "moxygenCtorInit";
            var copies = new System.Text.StringBuilder();
            foreach (var c in ctors)
            {
                var text = apex.Substring(c.Body, c.BodyEnd - c.Body + 1);
                var local = Calls(c).Select(at => (at - c.Body, 4, init)).ToList();
                foreach (var e in local) edits.Add((c.Body + e.Item1, 4, init));
                copies.Append($"\nprivate void {init}{apex.Substring(c.Paren, c.ParenEnd - c.Paren + 1)} {Apply(text, local)}\n");
            }
            edits.Add((type.Close, 0, copies.ToString()));
        }
        return Apply(apex, edits);
    }
}
