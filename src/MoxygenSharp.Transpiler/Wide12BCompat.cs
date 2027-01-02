using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// (Integer) and (Long) casts of an aggregate column reject the Decimal that SUM() and AVG() return.
internal static class Wide12BCompat
{
    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            if (!text.ToString().Contains(".UserGet(")) return;
            SemanticModel model = null;
            var changes = new List<TextChange>();
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not MemberAccessExpressionSyntax access || call.ArgumentList.Arguments.Count != 1) continue;
                var owner = access.Expression.ToString();
                var target = (owner, access.Name.Identifier.ValueText) switch
                {
                    ("ApexUnbox" or "ApexUnboxValue", "ToInt") or ("ApexBoxing", "ToInteger") => "CastToInteger",
                    ("ApexUnbox" or "ApexBoxing", "ToLong") => "CastToLong",
                    _ => null
                };
                if (target == null) continue;
                var arg = call.ArgumentList.Arguments[0].Expression;
                while (arg is ParenthesizedExpressionSyntax p) arg = p.Expression;
                if (arg is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "UserGet" } get }) continue;
                model ??= compilation.GetSemanticModel(tree);
                if (model.GetSymbolInfo(arg).Symbol is IMethodSymbol { ContainingType.Name: "SObject" or "AggregateResult" })
                    changes.Add(new TextChange(get.Name.Span, target));
            }
            if (changes.Count > 0) edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }
}
