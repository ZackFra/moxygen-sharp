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

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser) =>
        Binds(Texts(compilation, isUser), isUser);

    // Leftover String.valueOf calls print booleans as "True", and a dynamic argument hides the
    // string result from later calls on it.
    private static CSharpCompilation Texts(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var all = text.ToString();
            if (!all.Contains("String.valueOf(") && !all.Contains("ApexText.ValueOf(")) return;
            SemanticModel model = null;
            var changes = new List<(int At, int Len, int Order, string Text)>();
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not MemberAccessExpressionSyntax access || call.ArgumentList.Arguments.Count != 1) continue;
                var name = access.Name.Identifier.ValueText;
                if (name is not ("valueOf" or "ValueOf")) continue;
                var owner = access.Expression.ToString();
                var arg = call.ArgumentList.Arguments[0].Expression;
                if (name == "valueOf")
                {
                    if (owner is not ("String" or "Apex.System.String" or "global::Apex.System.String")) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    var info = model.GetSymbolInfo(call);
                    var target = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                    if (target is IMethodSymbol m && (m.ContainingType.Name != "String" || m.ContainingType.ContainingNamespace?.ToDisplayString() != "Apex.System")) continue;
                    if (target == null && model.GetTypeInfo(arg).Type?.TypeKind != TypeKind.Dynamic) continue;
                    changes.Add((access.SpanStart, access.Span.Length, 0, "global::Apex.System.ApexText.ValueOf"));
                }
                else if (!owner.EndsWith("ApexText")) continue;
                model ??= compilation.GetSemanticModel(tree);
                if (model.GetTypeInfo(arg).Type?.TypeKind != TypeKind.Dynamic) continue;
                changes.Add((arg.SpanStart, 0, 1_000_000_000 - arg.Span.Length, "(object)("));
                changes.Add((arg.Span.End, 0, -1_000_000_000 + arg.Span.Length, ")"));
            }
            if (changes.Count == 0) return;
            var merged = changes.GroupBy(c => c.At).OrderBy(g => g.Key)
                .Select(g => new TextChange(new TextSpan(g.Key, g.Max(c => c.Len)), string.Concat(g.OrderBy(c => c.Order).Select(c => c.Text))));
            edits.Add((tree, tree.WithChangedText(text.WithChanges(merged))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    private static CSharpCompilation Binds(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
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
