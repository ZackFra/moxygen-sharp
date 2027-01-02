using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Apex reads a field through a null SObject held in an instance field as null.
// Locals, parameters, static fields, and Id reads still throw.
internal sealed partial class StandardFieldRewriter
{
    private static readonly Regex InstanceField = new(@"(?<=[;{}\]]\s*)(?<mods>(?:(?:public|private|protected|internal|readonly|new)\s+)+)(?<t>[A-Z]\w*)\s+(?<n>@?\w+)\s*(?:;|=(?![=>]))", RegexOptions.Compiled);
    private static readonly Regex FieldRead = new(@"(?<![\w.])this\.(?<n>@?\w+)(?=\s*\.\s*(?<f>[A-Za-z]\w*)\b(?!\s*\())", RegexOptions.Compiled);

    private string RewriteNullFieldReads(string code)
    {
        if (!code.Contains("this.")) return code;
        var masked = SourceScanner.Mask(code, true);
        var fields = new Dictionary<string, string>();
        foreach (Match m in InstanceField.Matches(masked))
        {
            var name = m.Groups["n"].Value;
            var type = m.Groups["t"].Value;
            fields[name] = fields.TryGetValue(name, out var seen) && seen != type ? null : type;
        }
        if (!fields.Values.Any(IsRecord)) return code;
        var edits = new List<(int, int, string)>();
        foreach (Match m in FieldRead.Matches(masked))
        {
            var type = fields.GetValueOrDefault(m.Groups["n"].Value);
            var member = m.Groups["f"].Value;
            if (!IsRecord(type) || member is "Id" or "id" or "ID" || FindRel(type, member) != null) continue;
            if (!ReadsThrough(masked, type, m.Index + m.Length)) continue;
            edits.Add((m.Index, m.Length, $"RelationshipAccess.Through({m.Value})"));
        }
        return SourceScanner.Apply(code, edits);
    }
}
