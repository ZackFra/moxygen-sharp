using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MoxygenSharp.Transpiler;

internal static class Wide5BCompat
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private static readonly Regex Level = new(@"(?<![\w.])AccessLevel\s*\.\s*(?=(?:USER_MODE|SYSTEM_MODE)\b)", I);
    private static readonly Regex LevelName = new(@"(?<![\w.])(?:System\s*\.\s*)?AccessLevel\s+accessLevel\b", I);
    private static readonly Regex Signature = new(@"\bnew\s+(?:System\s*\.\s*)?QueueableDuplicateSignature\s*\.\s*Builder\s*\(", I);
    private static readonly Regex DmlOverride = new(@"\boverride\s+(?<t>(?:global\s+|public\s+)?(?:List\s*<[^>]*>|String\s*\[\s*\]|Integer|String|(?:System\s*\.\s*)?StatusCode))\s+(?<n>getDml(?:Id|Index|Message|StatusCode|Type|FieldNames|Fields)|getNumDml|getLineNumber)\s*\((?<p>[^)]*)\)\s*\{", I);

    private static string Edit(string code, string masked, Regex rx, Func<Match, string> f)
    {
        var edits = new List<(int, int, string)>();
        foreach (Match m in rx.Matches(masked))
            if (f(m) is { } text) edits.Add((m.Index, m.Length, text));
        return edits.Count == 0 ? code : SourceScanner.Apply(code, edits);
    }

    public static string Preprocess(string apex, string ns)
    {
        if (ns == "Moxygen" || apex == null) return apex;
        // A variable named accessLevel hides the type in C#.
        if (apex.Contains("AccessLevel", StringComparison.OrdinalIgnoreCase) && LevelName.IsMatch(apex))
            apex = Edit(apex, SourceScanner.Mask(apex, false), Level, _ => "System.AccessLevel.");
        if (apex.Contains("QueueableDuplicateSignature", StringComparison.OrdinalIgnoreCase))
            apex = Edit(apex, SourceScanner.Mask(apex, false), Signature, _ => "QueueableDuplicateSignature.Builder(");
        if (apex.Contains("override", StringComparison.OrdinalIgnoreCase) && DmlOverride.IsMatch(apex)) apex = Overrides(apex);
        return apex;
    }

    // Overrides of Exception members whose runtime signature differs from the Apex one.
    private static string Overrides(string apex)
    {
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match m in DmlOverride.Matches(masked))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var name = m.Groups["n"].Value;
            var type = m.Groups["t"].Value;
            if (type.EndsWith("StatusCode", StringComparison.OrdinalIgnoreCase)) type = "String";
            var p = m.Groups["p"].Value.Trim();
            var arg = p.Length == 0 ? "" : p.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)[^1];
            var body = apex.Substring(open, close - open + 1);
            var hidden = "mx_" + name;
            var call = $"{hidden}({arg})";
            edits.Add((m.Index, close - m.Index + 1,
                $"override {type} {name}({p}) {{ return {call}; }} private {type} {hidden}({p}) {body}"));
        }
        return edits.Count == 0 ? apex : SourceScanner.Apply(apex, edits);
    }

    private static readonly Regex OuterStatic = new(@"(?m)^        (?:\[[^\]]*\]\s*)*(?:public|private|protected|internal)\s+static\s+[\w<>\[\],.? ]+?\s+(?<n>toString|equals|hashCode)\s*\((?<p>[^)]+)\)");
    private static readonly Regex ClassHead = new(@"(?m)^(?<i> *)(?:\[[^\]]*\]\s*)*(?:[\w]+ )*class (?<n>\w+)");

    public static void Apply(IEnumerable<TranspileResult> results, string ns)
    {
        if (ns == "Moxygen") return;
        foreach (var r in results)
        {
            if (!r.Success || !File.Exists(r.OutputPath)) continue;
            var code = File.ReadAllText(r.OutputPath);
            var next = Fix(code);
            if (next != code) File.WriteAllText(r.OutputPath, next);
        }
    }

    private static string Fix(string code)
    {
        if (code.Contains("mx_get"))
            code = Regex.Replace(code, @"override\s+(?<t>[\w<>.]+)\s+(?<n>\w+)\((?<p>[^)]*)\)\s*\{(?:\s*if \(global::Apex\.System\.ClassStubs[^\n]*)?\s*return mx_\k<n>\((?<a>[^)]*)\);\s*\}", m =>
            {
                var n = m.Groups["n"].Value;
                var a = m.Groups["a"].Value;
                var t = n is "getNumDml" or "getDmlIndex" or "getLineNumber" ? "int" : n == "getDmlFieldNames" ? "List<string>" : n == "getDmlFields" ? "List<SObjectField>" : "string";
                var call = $"mx_{n}({a})";
                if (t == "int") call = $"(int){call}";
                return $"override {t} {n}({(a.Length == 0 ? "" : "int " + a)}) {{ return {call}; }}";
            });

        // Unqualified calls in inner classes reach the outer class's static overloads.
        if (code.Contains("static ") && Regex.IsMatch(code, @"(?<![\w.])(?:toString|equals|hashCode)\("))
        {
            var masked = SourceScanner.Mask(code, true);
            var heads = ClassHead.Matches(masked).Where(h => h.Groups["i"].Length >= 4).ToList();
            if (heads.Count > 1)
            {
                var outer = heads[0].Groups["n"].Value;
                var edits = new List<(int, int, string)>();
                foreach (var g in OuterStatic.Matches(masked).GroupBy(m => m.Groups["n"].Value))
                {
                    var arity = g.Select(m => m.Groups["p"].Value.Split(',').Length).ToHashSet();
                    foreach (Match h in heads.Skip(1))
                    {
                        if (h.Groups["i"].Length != 8) continue;
                        var open = masked.IndexOf('{', h.Index);
                        var close = SourceScanner.FindClose(masked, open);
                        if (close < 0) continue;
                        var body = masked.Substring(open, close - open);
                        if (Regex.IsMatch(body, @"[\w>\]]\s+" + g.Key + @"\s*\([^)]+\)\s*\{")) continue;
                        foreach (Match c in Regex.Matches(body, @"(?<![\w.])" + g.Key + @"\s*\("))
                        {
                            var o = c.Index + c.Length - 1;
                            var e = SourceScanner.FindClose(body, o);
                            if (e < 0) continue;
                            var args = body.Substring(o + 1, e - o - 1);
                            if (args.Trim().Length == 0 || !arity.Contains(SourceScanner.SplitArgs(args, true).Count)) continue;
                            edits.Add((open + c.Index, 0, outer + "."));
                        }
                    }
                }
                if (edits.Count > 0) code = SourceScanner.Apply(code, edits);
            }
        }
        return code;
    }

    private static bool Wrapper(ITypeSymbol t) => t is { Name: "ApexInteger" or "ApexLong" or "ApexDouble" or "ApexDecimal" or "ApexBoolean" } && t.ContainingNamespace?.ToDisplayString() == "Apex.System";

    // `decimal? ?? ApexDecimal` has type decimal in C# and throws when both sides are null.
    public static CSharpCompilation Coalesce(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new global::System.Collections.Concurrent.ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            if (!text.ToString().Contains("??")) return;
            SemanticModel model = null;
            var spans = new List<(int At, int Order, string Text)>();
            foreach (var b in tree.GetRoot().DescendantNodes().OfType<BinaryExpressionSyntax>())
            {
                if (!b.IsKind(SyntaxKind.CoalesceExpression) || b.Right is LiteralExpressionSyntax) continue;
                model ??= compilation.GetSemanticModel(tree);
                var right = model.GetTypeInfo(b.Right).Type;
                if (!Wrapper(right)) continue;
                var left = model.GetTypeInfo(b.Left).Type as INamedTypeSymbol;
                if (left?.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T) continue;
                if (left.TypeArguments[0].SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Double or SpecialType.System_Decimal or SpecialType.System_Boolean)) continue;
                var info = model.GetTypeInfo(b);
                if (info.Type == null || !info.Type.IsValueType) continue;
                var target = info.ConvertedType;
                if (target == null || !(Wrapper(target) || target.SpecialType == SpecialType.System_Object || target.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)) continue;
                if (b.Parent is ArgumentSyntax && model.GetSymbolInfo(b.Parent.Parent?.Parent) is { Symbol: IMethodSymbol { IsGenericMethod: true } }) continue;
                spans.Add((b.Left.SpanStart, 1_000_000_000 - b.Left.Span.Length, $"global::Apex.System.ApexBoxing.To{right.Name[4..]}("));
                spans.Add((b.Left.Span.End, -1_000_000_000 + b.Left.Span.Length, ")"));
            }
            if (spans.Count == 0) return;
            var changes = spans.GroupBy(e => e.At).OrderBy(g => g.Key)
                .Select(g => new Microsoft.CodeAnalysis.Text.TextChange(new Microsoft.CodeAnalysis.Text.TextSpan(g.Key, 0), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))));
            edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    public const string DropPlus = "drop+";

    // Apex lists convert implicitly to List<Object>.
    public static string Widen(string from, string to) =>
        from.StartsWith("Apex.System.List<") && to == "Apex.System.List<object>" ? "global::Apex.System.ApexCovariance.Up<global::Apex.System.List<object>>(" : null;
}

public static partial class CustomObjectSupport
{
    private static readonly Regex HistoryUse = new(@"\b([A-Za-z][A-Za-z0-9_]*?)__History\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static bool IsHistory(string name) => name.EndsWith("__History", StringComparison.OrdinalIgnoreCase);

    internal static void AddHistories(List<CustomObject> objects, IEnumerable<string> sources)
    {
        var stems = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var src in sources)
        {
            if (src == null || !src.Contains("__History", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (Match m in HistoryUse.Matches(SourceScanner.Mask(src, false))) stems.Add(m.Groups[1].Value);
        }
        AddQueriedHistories(objects, sources, stems);
        foreach (var stem in stems)
        {
            var parent = objects.FirstOrDefault(o => o.Name.Equals(stem + "__c", StringComparison.OrdinalIgnoreCase));
            if (parent == null || objects.Any(o => o.Name.Equals(stem + "__History", StringComparison.OrdinalIgnoreCase))) continue;
            var h = new CustomObject { Name = parent.Name[..^1] + "History" };
            h.Fields.Add(new CustomField { Name = "ParentId", Type = "Lookup", ReferenceTo = parent.Name, RelationshipName = "Parent" });
            h.Fields.Add(new CustomField { Name = "Field", Type = "Picklist" });
            h.Fields.Add(new CustomField { Name = "DataType", Type = "Picklist" });
            h.Fields.Add(new CustomField { Name = "OldValue", Type = "Text" });
            h.Fields.Add(new CustomField { Name = "NewValue", Type = "Text" });
            objects.Add(h);
        }
    }

    internal static string HistoryMembers(CustomObject custom, IReadOnlyList<CustomObject> objects)
    {
        if (IsHistory(custom.Name))
        {
            var parent = custom.Name[..^9] + "__c";
            return $"    public {parent} Parent {{ get => getSObject(\"Parent\") as {parent}; set => putSObject(\"Parent\", value); }}\n";
        }
        if (!custom.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) return "";
        var h = custom.Name[..^3] + "__History";
        return objects.Any(o => o.Name.Equals(h, StringComparison.OrdinalIgnoreCase))
            ? $"    public List<{h}> Histories => CustomShareRuntime.Histories<{h}>(this);\n" : "";
    }

    internal static string HistoryRegistration(IReadOnlyList<CustomObject> objects) =>
        string.Concat(objects.Where(o => IsHistory(o.Name)).Select(o => $"        CustomShareRuntime.RegisterHistory(\"{o.Name}\", \"{o.Name[..^9]}__c\");\n"));
}
