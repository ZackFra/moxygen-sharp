using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Carries the project namespace and @JsonAccess rules into the runtime.
internal static class ProjectAccessSupport
{
    private const string Rt = "global::Apex.System.";
    private static readonly Regex ClassDecl = new(@"(?<![\w.])class\s+(?<n>[A-Za-z_]\w*)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Access = new(@"@\s*JsonAccess\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Never = new(@"\b(?<k>serializable|deserializable)\s*=\s*'(?:never|(?<p>samePackage))'", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex OwnName = new(@"(?m)^[ \t]*(?<m>(?:(?:public|private|protected|internal|static|virtual|abstract|override|new|sealed)\s+)*)string\s+getName\s*\(\s*\)", RegexOptions.Compiled);

    public static string Emit(string ns, IEnumerable<string> sources, IEnumerable<TranspileResult> results)
    {
        var calls = new StringBuilder();
        if (ns != null)
        {
            calls.AppendLine($"        {Rt}ProjectNamespace.Register(\"{ns}\");");
            var files = results.Where(r => r.Success && File.Exists(r.OutputPath)).Select(r => (r.OutputPath, Code: File.ReadAllText(r.OutputPath))).ToList();
            foreach (var (file, code) in files.Where(f => f.Code.Contains("getName")))
            {
                var masked = SourceScanner.Mask(code, true);
                var edits = Regex.Matches(masked, @"(?<=\.)(?<!(?:UserInfo|Site|Network|Label|cacheBuilder|builder)\s*\.)getName(?=\s*\(\s*\))")
                    .Select(m => (m.Index, m.Length, "MxName")).ToList();
                // User classes with their own getName() answer to the same call.
                foreach (Match m in OwnName.Matches(masked))
                {
                    var mods = m.Groups["m"].Value;
                    if (mods.Contains("override")) continue;
                    var kind = mods.Contains("static") ? "static " : "";
                    edits.Add((m.Index, 0, $"public {kind}{(kind == "" ? "new " : "")}string MxName() => getName();\n"));
                }
                if (edits.Count > 0) File.WriteAllText(file, SourceScanner.Apply(code, edits));
            }
        }

        foreach (var source in sources)
        {
            if (source.IndexOf("jsonaccess", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var masked = SourceScanner.Mask(source, false);
            foreach (Match m in Access.Matches(masked))
            {
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var denied = Never.Matches(source.Substring(open, close - open)).Where(x => ns == null || !x.Groups["p"].Success).Select(x => x.Groups["k"].Value.ToLowerInvariant()).ToHashSet();
                if (denied.Count == 0) continue;
                var decl = ClassDecl.Match(masked, close);
                if (!decl.Success) continue;
                var path = new List<string> { decl.Groups["n"].Value };
                foreach (Match outer in ClassDecl.Matches(masked).Reverse())
                {
                    if (outer.Index >= m.Index) continue;
                    var body = masked.IndexOf('{', outer.Index);
                    if (body >= 0 && body < m.Index && SourceScanner.FindClose(masked, body) > m.Index) path.Insert(0, outer.Groups["n"].Value);
                }
                calls.AppendLine($"        {Rt}JsonAccessRules.Register(\"{string.Join(".", path)}\", {(denied.Contains("serializable") ? "false" : "true")}, {(denied.Contains("deserializable") ? "false" : "true")});");
            }
        }

        return calls.Length == 0 ? null : "internal static class MoxygenProjectAccess\n{\n    [global::System.Runtime.CompilerServices.ModuleInitializer]\n    internal static void Register()\n    {\n" + calls + "    }\n}\n";
    }
}
