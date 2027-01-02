using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// A null Set bound in inline SOQL behaves differently from a null List, so the runtime has to know which was declared.
internal static class Wide24MBinds
{
    private static readonly Regex InBind = new(@"\bIN\s*:", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Calls = new(@"^(?:query(?:One|OneOrNull|Aggregate|AggregateOne|AggregateOneOrNull|Locator)?|Query|aggregates|countQuery)$", RegexOptions.Compiled);

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var all = text.ToString();
            if (!all.Contains("Soql.") || !InBind.IsMatch(all)) return;
            SemanticModel model = null;
            var changes = new List<TextChange>();
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not MemberAccessExpressionSyntax access || call.ArgumentList.Arguments.Count < 2) continue;
                if (!Calls.IsMatch(access.Name.Identifier.ValueText) || !access.Expression.ToString().EndsWith("Soql")) continue;
                var args = call.ArgumentList.Arguments;
                var at = args[0].Expression is LiteralExpressionSyntax ? 0 : 1;
                if (args[at].Expression is not LiteralExpressionSyntax { Token.Value: string soql } || !InBind.IsMatch(soql)) continue;
                for (var i = at + 1; i < args.Count; i++)
                {
                    var e = args[i].Expression;
                    if (e is ObjectCreationExpressionSyntax) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetTypeInfo(e).Type is not INamedTypeSymbol { Name: "Set", Arity: 1 } t || t.ContainingNamespace?.ToDisplayString() != "Apex.System") continue;
                    changes.Add(new TextChange(new TextSpan(e.SpanStart, 0), "global::Apex.ApexSharp.Soql.W24MSetBind("));
                    changes.Add(new TextChange(new TextSpan(e.Span.End, 0), ")"));
                }
            }
            if (changes.Count > 0) edits.Add((tree, tree.WithChangedText(text.WithChanges(changes.OrderBy(c => c.Span.Start)))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }
}
