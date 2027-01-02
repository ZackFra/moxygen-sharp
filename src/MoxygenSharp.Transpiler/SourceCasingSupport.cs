using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Aligns identifier spellings that Apex treats as equal before later passes read them.
internal static class SourceCasingSupport
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    [ThreadStatic] private static Dictionary<string, string> recased;
    [ThreadStatic] private static Regex recasedUse;

    private static readonly Regex TopDecl = new(@"(?<![\w.])(?:class|interface|enum)\s+([A-Za-z_]\w*)", I);
    private static readonly Regex PluginType = new(@"(?<![\w.])Process\s*\.\s*(Plugin|PluginRequest|PluginResult|PluginDescribeResult)\b(?:\s*\.\s*(InputParameter|OutputParameter|ParameterType)\b(?:\s*\.\s*(BOOLEAN|DATETIME|DATE|DOUBLE|FLOAT|ID|INTEGER|LONG|STRING)\b)?)?", I);
    private static readonly Regex DescribeLocal = new(@"(?<=[;{}]\s*)(?:final\s+)?(?:Schema\s*\.\s*)?Describe(?:SObject|Field)Result\s+(sobjecttype|sobjectfield|schema)\b(?=\s*[=;])", I);

    private static readonly Regex MdtDecl = new(@"(?<![\w.])(?:[A-Za-z]\w*__mdt|(?:List\s*<\s*[A-Za-z]\w*__mdt|Map\s*<\s*\w+\s*,\s*[A-Za-z]\w*__mdt)\s*>)\s+([A-Za-z_]\w*)\s*(?=[=;,:)])", I);
    private static readonly Regex MdtField = new(@"(?<![\w.])(?:this\s*\.\s*)?([A-Za-z_]\w*)(?:\s*\[[^\]]*\]|\s*\.\s*get\s*\([^()]*\))?\s*\??\.\s*(label|developername|masterlabel)\b(?!\s*\()", I);
    private static readonly Regex MdtNew = new(@"\bnew\s+[A-Za-z]\w*__mdt\s*\(", I);
    private static readonly Regex MdtArg = new(@"(?<=[(,])\s*(label|developername|masterlabel)(?=\s*=)", I);
    private static string MdtName(string v) => Canon(v, "Label", "DeveloperName", "MasterLabel", "NamespacePrefix", "QualifiedApiName");

    public static void Begin(IEnumerable<string> classFiles)
    {
        End();
        foreach (var file in classFiles)
        {
            var stem = Path.GetFileNameWithoutExtension(file);
            var text = File.ReadAllText(file);
            if (text.Contains(stem, StringComparison.Ordinal) && Regex.IsMatch(text, @"\b(?:class|interface|enum)\s+" + Regex.Escape(stem) + @"\b")) continue;
            var m = TopDecl.Match(SourceScanner.Mask(text, false));
            if (!m.Success || m.Groups[1].Value == stem || !m.Groups[1].Value.Equals(stem, StringComparison.OrdinalIgnoreCase)) continue;
            (recased ??= new(StringComparer.OrdinalIgnoreCase))[stem] = stem;
        }
        if (recased != null) recasedUse = new Regex(@"(?<![\w.@])(?:" + string.Join("|", recased.Keys.Select(Regex.Escape)) + @")\b", I);
    }

    public static void End() { recased = null; recasedUse = null; }

    private static readonly Regex TrailingCast = new(@"\(\s*(?:string|decimal|integer|double|long|boolean|date|datetime|id|object)\s*\)\s*$", I);

    // Text rewrites would read a cast that ends a line comment as applying to the next line.
    private static string DefuseComments(string apex)
    {
        char[] chars = null;
        for (var i = 0; i < apex.Length;)
        {
            var end = SourceScanner.SkipTrivia(apex, i, false);
            if (end == i) { i++; continue; }
            if (apex[i] == '/' && apex[i + 1] == '/')
            {
                var m = TrailingCast.Match(apex.Substring(i, end - i));
                if (m.Success)
                {
                    chars ??= apex.ToCharArray();
                    chars[i + m.Index] = '[';
                    chars[i + m.Index + m.Value.IndexOf(')')] = ']';
                }
            }
            i = end;
        }
        return chars == null ? apex : new string(chars);
    }

    private static string Canon(string value, params string[] names) => names.First(n => n.Equals(value, StringComparison.OrdinalIgnoreCase));

    public static string Apply(string apex)
    {
        var plugin = apex.Contains("Plugin", StringComparison.OrdinalIgnoreCase) && PluginType.IsMatch(apex);
        var local = apex.Contains("Describe", StringComparison.OrdinalIgnoreCase) && apex.Contains("Result", StringComparison.OrdinalIgnoreCase);
        if (apex.Contains("//")) apex = DefuseComments(apex);
        var mdt = apex.Contains("__mdt", StringComparison.OrdinalIgnoreCase);
        if (!plugin && !local && !mdt && recasedUse == null) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        if (recasedUse != null)
            foreach (Match m in recasedUse.Matches(masked))
            {
                var c = recased[m.Value];
                if (c != m.Value) edits.Add((m.Index, m.Length, c));
            }
        if (plugin)
            foreach (Match m in PluginType.Matches(masked))
            {
                var r = "ProcessPluginApi." + Canon(m.Groups[1].Value, "Plugin", "PluginRequest", "PluginResult", "PluginDescribeResult");
                if (m.Groups[2].Success) r += "." + Canon(m.Groups[2].Value, "InputParameter", "OutputParameter", "ParameterType");
                if (m.Groups[3].Success) r += "." + m.Groups[3].Value.ToUpperInvariant();
                edits.Add((m.Index, m.Length, r));
            }
        if (mdt)
        {
            void Fix(Group g) { var c = MdtName(g.Value); if (c != g.Value) edits.Add((g.Index, g.Length, c)); }
            var vars = MdtDecl.Matches(masked).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (vars.Count > 0)
                foreach (Match m in MdtField.Matches(masked)) if (vars.Contains(m.Groups[1].Value)) Fix(m.Groups[2]);
            foreach (Match m in MdtNew.Matches(masked))
            {
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                for (var a = MdtArg.Match(masked, open); a.Success && a.Index < close; a = a.NextMatch()) Fix(a.Groups[1]);
            }
        }
        if (local)
        {
            var done = new List<(int, int)>();
            foreach (Match m in DescribeLocal.Matches(masked))
            {
                var name = m.Groups[1];
                if (done.Any(d => name.Index > d.Item1 && name.Index < d.Item2)) continue;
                var depth = 0; var end = masked.Length;
                for (var i = name.Index; i < masked.Length; i++)
                {
                    if (masked[i] == '{') depth++;
                    else if (masked[i] == '}' && depth-- == 0) { end = i; break; }
                }
                done.Add((name.Index, end));
                var use = new Regex(@"(?<![\w.@])" + name.Value + @"\b(?!\s*\()", I);
                for (var u = use.Match(masked, name.Index); u.Success && u.Index < end; u = u.NextMatch())
                {
                    var b = SourceScanner.PrevNonSpace(masked, u.Index - 1);
                    if (u.Value is "SObjectType" or "SObjectField" or "Schema" && u.Index != name.Index) continue;
                    if (b >= 0 && masked[b] == '.') continue;
                    edits.Add((u.Index, u.Length, u.Value + "_local"));
                }
            }
        }
        return SourceScanner.Apply(apex, edits.DistinctBy(e => e.Item1).ToList());
    }
}
