using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Escapes class fields and methods named after C# keywords. The @ prefix keeps
// the reflected name, so JSON serialization still uses the Apex name.
internal static class KeywordMemberSupport
{
    private const string Keywords = "fixed|event|checked|unchecked|out|base|internal|readonly|sealed|delegate|as|is|in|using|namespace|struct|typeof|sizeof|stackalloc|unsafe|extern|explicit|implicit|foreach|uint|ulong|ushort|sbyte|bool|object|string|int|decimal|double|long|char|byte|float|short";

    // Keywords that generated code also uses in their C# meaning.
    private static readonly HashSet<string> QualifiedOnly = new()
    {
        "base", "as", "is", "in", "using", "namespace", "typeof", "foreach", "bool", "object", "string", "int", "decimal",
        "double", "long", "char", "byte", "float", "short"
    };

    private static readonly HashSet<string> ModifierWords = new() { "internal", "readonly", "sealed", "unsafe", "extern", "delegate", "event" };

    private const string Modifiers = @"(?:(?:public|private|protected|internal|static|readonly|virtual|override|abstract|sealed|new|const)\s+)*";

    private static readonly Regex Declaration = new(
        @"(?m)^[ \t]*(?:\[[^\]\n]*\]\s*)*" + Modifiers + @"(?<type>(?!return\b|new\b|else\b|case\b|throw\b|goto\b|using\b|namespace\b|class\b)[A-Za-z_][\w\.:]*(?:<[\w\.<>,\?\[\] ]+>)?(?:\[\])*\??)\s+(?<name>" + Keywords + @")\s*(?==|;|\{|\(|\r?$)");

    private static readonly Regex Use = new(@"(?<![\w@])(?:" + Keywords + @")\b");

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (string.Equals(ns, "Moxygen", StringComparison.Ordinal)) return;
        var files = results.Where(r => r.Success).Select(r => (Path: r.OutputPath, Code: File.ReadAllText(r.OutputPath))).ToList();
        var declared = new Dictionary<string, HashSet<string>>();
        var all = new HashSet<string>();
        foreach (var (path, code) in files)
        {
            var names = new HashSet<string>();
            declared[path] = names;
            if (!Use.IsMatch(code)) continue;
            foreach (Match m in Declaration.Matches(SourceScanner.Mask(code, true)))
            {
                var type = m.Groups["type"].Value;
                if (type is "class" or "interface" or "enum" or "in" or "is" or "as" or "do" or "break" or "continue" ||
                    Regex.IsMatch(Modifiers, @"\b" + Regex.Escape(type) + @"\b")) continue;
                names.Add(m.Groups["name"].Value);
            }

            names.UnionWith(Wide6BCompat.LaterKeywordLocals(SourceScanner.Mask(code, true)));
            all.UnionWith(names);
        }

        if (all.Count == 0) return;
        foreach (var (path, code) in files)
        {
            var masked = SourceScanner.Mask(code, true);
            var edits = new List<(int, int, string)>();
            foreach (Match m in Use.Matches(masked))
            {
                if (!all.Contains(m.Value)) continue;
                var b = SourceScanner.PrevNonSpace(masked, m.Index - 1);
                var qualified = b >= 0 && masked[b] == '.';
                if (!qualified)
                {
                    if (QualifiedOnly.Contains(m.Value) || !declared[path].Contains(m.Value)) continue;
                    var a = SourceScanner.NextNonSpace(masked, m.Index + m.Length);
                    if (ModifierWords.Contains(m.Value) && a < masked.Length && (SourceScanner.IsIdent(masked[a]) || masked[a] == '@')) continue;
                }

                edits.Add((m.Index, 0, "@"));
            }

            if (edits.Count > 0) File.WriteAllText(path, SourceScanner.Apply(code, edits));
        }
    }
}
