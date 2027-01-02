using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Routes casts to Iterable<Object> through a view and lets later type tests see the original collection.
internal static class IterableCasts
{
    private const string Rt = "global::Apex.System.";

    private static bool Named(ITypeSymbol t, string name) =>
        t is INamedTypeSymbol { IsGenericType: true } n && n.Name == name && n.ContainingNamespace?.ToDisplayString() == "Apex.System";

    private static bool Loose(ITypeSymbol t) => t != null && (t.SpecialType == SpecialType.System_Object || Named(t, "Iterable"));

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var trees = compilation.SyntaxTrees.Where(isUser).ToList();
        if (!trees.Any(t => t.GetText().ToString().Contains("Iterable<"))) return compilation;
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(trees, tree =>
        {
            var text = tree.GetText();
            SemanticModel model = null;
            var spans = new List<(int At, int Len, int Order, string Text)>();
            void Wrap(SyntaxNode outer, SyntaxNode inner, string fn)
            {
                var len = outer.Span.Length;
                spans.Add((outer.SpanStart, inner.SpanStart - outer.SpanStart, 1_000_000_000 - len, Rt + fn + "("));
                spans.Add((inner.Span.End, outer.Span.End - inner.Span.End, -1_000_000_000 + len, ")"));
            }

            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is CastExpressionSyntax cast)
                {
                    model ??= compilation.GetSemanticModel(tree);
                    var target = model.GetTypeInfo(cast.Type).Type;
                    if (target is not { IsReferenceType: true } || target.SpecialType is SpecialType.System_Object or SpecialType.System_String
                        || target.TypeKind is TypeKind.Error or TypeKind.TypeParameter or TypeKind.Array or TypeKind.Delegate) continue;
                    var from = model.GetTypeInfo(cast.Expression).Type;
                    if (from == null || from.TypeKind is TypeKind.Error or TypeKind.Dynamic || SymbolEqualityComparer.Default.Equals(from, target)) continue;
                    if (Named(target, "Iterable"))
                    {
                        if (((INamedTypeSymbol)target).TypeArguments[0].SpecialType == SpecialType.System_Object) Wrap(cast, cast.Expression, "ApexIterable.Of");
                        continue;
                    }
                    if (!Loose(from) || Named(target, "List") || Named(target, "Map") || Named(target, "Iterator") || target.Name.StartsWith("Apex")) continue;
                    if (cast.Ancestors().Any(a => a is AttributeSyntax)) continue;
                    Wrap(cast, cast.Expression, "IterableOrigin.Down<" + target.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ">");
                }
                else if (node is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.IsExpression))
                {
                    model ??= compilation.GetSemanticModel(tree);
                    var target = model.GetTypeInfo(b.Right).Type;
                    if (target is not { IsReferenceType: true } || target.SpecialType != SpecialType.None || target.TypeKind is TypeKind.Error or TypeKind.TypeParameter or TypeKind.Array) continue;
                    if (!Loose(model.GetTypeInfo(b.Left).Type)) continue;
                    if (Named(target, "Iterable"))
                    {
                        if (((INamedTypeSymbol)target).TypeArguments[0].SpecialType == SpecialType.System_Object) Wrap(b, b.Left, "ApexIterable.Is");
                        continue;
                    }
                    if (Named(target, "List") || Named(target, "Map") || Named(target, "Iterator")) continue;
                    Wrap(b, b.Left, "IterableOrigin.Is<" + target.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ">");
                }
            }
            if (spans.Count == 0) return;
            var changes = spans.GroupBy(e => e.At).OrderBy(g => g.Key)
                .Select(g => new TextChange(new TextSpan(g.Key, g.Max(x => x.Len)), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))));
            edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }
}
