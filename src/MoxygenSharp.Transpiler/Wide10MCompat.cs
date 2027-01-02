using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// `s += x` on a null string writes "null", and dividing doubles by zero throws.
internal static class Wide10MCompat
{
    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var source = text.ToString();
            if (!source.Contains("+=") && !source.Contains('/')) return;
            SemanticModel model = null;
            var spans = new List<(int At, int Len, int Order, string Text)>();
            void Wrap(SyntaxNode outer, SyntaxNode inner, string fn)
            {
                var len = outer.Span.Length;
                spans.Add((outer.SpanStart, inner.SpanStart - outer.SpanStart, 1_000_000_000 - len, "global::Apex.System." + fn + "("));
                spans.Add((inner.Span.End, outer.Span.End - inner.Span.End, -1_000_000_000 + len, ")"));
            }
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is AssignmentExpressionSyntax a && a.IsKind(SyntaxKind.AddAssignmentExpression) && a.Parent is ExpressionStatementSyntax && Simple(a.Left))
                {
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetTypeInfo(a.Left).Type?.SpecialType != SpecialType.System_String) continue;
                    var right = model.GetTypeInfo(a.Right).Type;
                    if (right == null || right.TypeKind is TypeKind.Error or TypeKind.Dynamic) continue;
                    var left = a.Left.ToString();
                    spans.Add((a.OperatorToken.SpanStart, a.OperatorToken.Span.Length, 0, $"= global::Apex.System.ApexInstanceOf.Text({left}) + ("));
                    spans.Add((a.Right.Span.End, 0, -1_000_000_000 + a.Span.Length, ")"));
                }
                else if (node is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.DivideExpression))
                {
                    if (b.Right is LiteralExpressionSyntax l) { if (!l.IsKind(SyntaxKind.NumericLiteralExpression) || Convert.ToDouble(l.Token.Value) != 0) continue; }
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetSymbolInfo(b).Symbol is not IMethodSymbol { MethodKind: MethodKind.BuiltinOperator, ReturnType.SpecialType: SpecialType.System_Double }) continue;
                    if (model.GetTypeInfo(b).Type?.SpecialType != SpecialType.System_Double || model.GetConstantValue(b).HasValue) continue;
                    Wrap(b, b, "Wide10MCompat.Divide");
                    spans.Add((b.OperatorToken.SpanStart, 1, 0, ","));
                }
            }
            if (spans.Count == 0) return;
            var changes = spans.GroupBy(e => e.At).OrderBy(g => g.Key)
                .Select(g => new TextChange(new TextSpan(g.Key, g.Max(e => e.Len)), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))));
            edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    // Only targets that are safe to evaluate twice.
    private static bool Simple(ExpressionSyntax e) => e switch
    {
        IdentifierNameSyntax or ThisExpressionSyntax => true,
        MemberAccessExpressionSyntax m => m.IsKind(SyntaxKind.SimpleMemberAccessExpression) && Simple(m.Expression),
        _ => false
    };
}
