using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

internal static class Wide8CCompat
{
    // Routes SObject.put calls written in user Apex through the editability check.
    public static CSharpCompilation UserPuts(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            if (!text.ToString().Contains(".put(")) return;
            SemanticModel model = null;
            var changes = new List<TextChange>();
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not MemberAccessExpressionSyntax { Name.Identifier.Text: "put" } access || call.ArgumentList.Arguments.Count != 2) continue;
                if (call.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax { Token.ValueText: var lit } && (lit.Contains("__") && !lit.EndsWith("__r", StringComparison.OrdinalIgnoreCase) || lit is "Id")) continue;
                model ??= compilation.GetSemanticModel(tree);
                if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol { ContainingType: { Name: "SObject" } t } || t.ContainingNamespace?.ToDisplayString() != "Apex.System") continue;
                changes.Add(new TextChange(access.Name.Span, "UserPut"));
            }
            if (changes.Count > 0) edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }
}
