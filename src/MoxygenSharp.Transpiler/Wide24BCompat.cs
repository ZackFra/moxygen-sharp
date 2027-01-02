using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

internal static class Wide24BCompat
{
    private static readonly Regex RecordTarget = new(@"(?<![\w>.\]])(?:(?:global::)?Apex\.(?:System|SObjects)\.)?(?<type>[A-Za-z_]\w*)\s+@?\w+\s*=\s*$", RegexOptions.Compiled);

    // `[SELECT ...].clone()` copies one record when the result goes into a record variable.
    public static bool TakesRecord(string masked, int at)
    {
        var start = global::System.Math.Max(0, at - 200);
        var m = RecordTarget.Match(masked.Substring(start, at - start));
        return m.Success && m.Groups["type"].Value is not ("var" or "dynamic" or "object" or "Object" or "QueryRows");
    }

    // Routes relationship access and clear() written in user Apex through the checked entry points.
    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var raw = text.ToString();
            if (!raw.Contains("SObject(") && !raw.Contains(".clear(")) return;
            SemanticModel model = null;
            var changes = new List<TextChange>();
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not MemberAccessExpressionSyntax access) continue;
                var to = (access.Name.Identifier.Text, call.ArgumentList.Arguments.Count) switch
                {
                    ("getSObject", 1) => "W24BGetSObject",
                    ("putSObject", 2) => "W24BPutSObject",
                    ("clear", 0) => "W24BClear",
                    _ => null
                };
                if (to == null) continue;
                model ??= compilation.GetSemanticModel(tree);
                if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol { ContainingType: { Name: "SObject" } t } || t.ContainingNamespace?.ToDisplayString() != "Apex.System") continue;
                changes.Add(new TextChange(access.Name.Span, to));
            }
            if (changes.Count > 0) edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }
}
