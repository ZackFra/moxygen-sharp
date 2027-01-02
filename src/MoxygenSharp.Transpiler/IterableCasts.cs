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

    // Aggregate results are SObjects in Apex, so tests and casts between the two go through the runtime.
    private static bool Record(SyntaxNode type) => type.ToString() is "SObject" or "AggregateResult" or "Apex.System.SObject" or "Apex.System.AggregateResult";

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var trees = compilation.SyntaxTrees.Where(isUser).ToList();
        var iterable = trees.Any(t => t.GetText().ToString().Contains("Iterable<"));
        var aggregates = trees.Any(t => t.GetText().ToString() is var s && (s.Contains("AggregateResult") || s.Contains("aggregat", StringComparison.OrdinalIgnoreCase) || s.Contains("GROUP BY", StringComparison.OrdinalIgnoreCase)));
        if (!iterable && !aggregates) return compilation;
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(trees, tree =>
        {
            var text = tree.GetText();
            if (!iterable && text.ToString() is var raw && !raw.Contains("SObject") && !raw.Contains("AggregateResult") && !raw.Contains(".get(")) return;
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
                if (aggregates && node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "get" } access, ArgumentList.Arguments.Count: 1 } call)
                {
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetSymbolInfo(call).Symbol is IMethodSymbol { ContainingType.Name: "SObject" or "AggregateResult" } get && get.Parameters[0].Type.SpecialType == SpecialType.System_String)
                        spans.Add((access.Name.SpanStart, access.Name.Span.Length, 0, "UserGet"));
                    continue;
                }
                if (node is CastExpressionSyntax cast)
                {
                    if (!iterable && !Record(cast.Type)) continue;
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
                    if (!iterable && !Record(b.Right)) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    var target = model.GetTypeInfo(b.Right).Type;
                    if (target is not { IsReferenceType: true } || target.SpecialType != SpecialType.None || target.TypeKind is TypeKind.Error or TypeKind.TypeParameter or TypeKind.Array) continue;
                    var left = model.GetTypeInfo(b.Left).Type;
                    if (!Loose(left) && !(Record(b.Right) && left?.Name is "SObject" or "AggregateResult" && left.Name != target.Name)) continue;
                    if (Named(target, "Iterable"))
                    {
                        if (((INamedTypeSymbol)target).TypeArguments[0] is { SpecialType: SpecialType.System_Object }) Wrap(b, b.Left, "ApexIterable.Is");
                        else if (((INamedTypeSymbol)target).TypeArguments[0] is { IsReferenceType: true, TypeKind: TypeKind.Class or TypeKind.Interface } el) Wrap(b, b.Left, "Wide22CLanguage.IsIterable<" + el.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ">");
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
