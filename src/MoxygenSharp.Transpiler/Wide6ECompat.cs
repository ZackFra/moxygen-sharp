using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

internal static class Wide6ECompat
{
    private const string Open = "global::Apex.System.Wide6ECompat.Bounded(";

    // Apex refuses concatenated strings longer than ten million characters.
    public static CSharpCompilation BoundStrings(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var source = text.ToString();
            if (source.IndexOf('+') < 0 || source.Contains(Open)) return;
            SemanticModel model = null;
            var changes = new List<(int At, int Order, string Text)>();
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression))
                {
                    if (b.Parent is BinaryExpressionSyntax up && up.IsKind(SyntaxKind.AddExpression)) continue;
                    if (Dynamic(b) < 2 || Fixed(b)) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetTypeInfo(b).Type?.SpecialType != SpecialType.System_String) continue;
                    Wrap(changes, b.Span);
                }
                else if (node is AssignmentExpressionSyntax s && s.IsKind(SyntaxKind.AddAssignmentExpression) && s.Left is IdentifierNameSyntax && Dynamic(s.Right) > 0)
                {
                    if (s.Parent is not (ExpressionStatementSyntax or ForStatementSyntax)) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetTypeInfo(s.Left).Type?.SpecialType != SpecialType.System_String) continue;
                    var left = s.Left.ToString();
                    changes.Add((s.OperatorToken.SpanStart, int.MinValue, "= " + Open + left + " + "));
                    changes.Add((s.Span.End, -1_000_000_000 + s.Span.Length, ")"));
                }
            }
            if (changes.Count == 0) return;
            var merged = changes.GroupBy(e => e.At).OrderBy(g => g.Key)
                .Select(g => new TextChange(new TextSpan(g.Key, g.Any(x => x.Order == int.MinValue) ? 2 : 0), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))));
            edits.Add((tree, tree.WithChangedText(text.WithChanges(merged))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    private static void Wrap(List<(int, int, string)> changes, TextSpan s)
    {
        changes.Add((s.Start, 1_000_000_000 - s.Length, Open));
        changes.Add((s.End, -1_000_000_000 + s.Length, ")"));
    }

    private static int Dynamic(ExpressionSyntax e) => e switch
    {
        LiteralExpressionSyntax => 0,
        BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression) => Dynamic(b.Left) + Dynamic(b.Right),
        _ => 1,
    };

    private static bool Fixed(SyntaxNode n) => n.Ancestors().Any(a => a is AttributeSyntax or ParameterSyntax or PatternSyntax or SwitchLabelSyntax || a is FieldDeclarationSyntax f && f.Modifiers.Any(SyntaxKind.ConstKeyword) || a is LocalDeclarationStatementSyntax { IsConst: true });
}
