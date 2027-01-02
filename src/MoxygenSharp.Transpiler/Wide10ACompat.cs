using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Marks collections built by user Apex so explicit casts honor their declared type,
// and routes bulk collection calls through the null checks Apex applies.
internal static class Wide10ACompat
{
    private const string Rt = "global::Apex.System.Wide10ACompat.";

    private static bool Is(ITypeSymbol t, string name) =>
        t is INamedTypeSymbol n && n.Name == name && n.ContainingNamespace?.ToDisplayString() == "Apex.System";

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var source = text.ToString();
            if (!source.Contains("new List<") && !source.Contains("new Map<") && !source.Contains("All(") && !source.Contains("deserializeUntyped") &&
                !source.Contains("ApexBoxing.ToBoolean(") && !source.Contains("ApexBoxing.ToInteger(")) return;
            SemanticModel model = null;
            SemanticModel Model() => model ??= compilation.GetSemanticModel(tree);
            var spans = new List<(int At, int Len, int Order, string Text)>();

            void Wrap(SyntaxNode outer, SyntaxNode inner, string fn)
            {
                var len = outer.Span.Length;
                spans.Add((outer.SpanStart, inner.SpanStart - outer.SpanStart, 1_000_000_000 - len, Rt + fn + "("));
                spans.Add((inner.Span.End, outer.Span.End - inner.Span.End, -1_000_000_000 + len, ")"));
            }

            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is ObjectCreationExpressionSyntax { Type: GenericNameSyntax { Identifier.ValueText: "List" or "Map" } } made)
                {
                    var type = Model().GetTypeInfo(made).Type;
                    var args = made.ArgumentList?.Arguments ?? default;
                    if (Is(type, "Map") && args.Count == 1 && Model().GetSymbolInfo(made).Symbol is IMethodSymbol ctor && ctor.Parameters[0].Type.Name != "IEqualityComparer")
                        Wrap(args[0].Expression, args[0].Expression, "Source");
                    if (Is(type, "List") || Is(type, "Map")) Wrap(made, made, "Declared");
                    continue;
                }
                if (node is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access, ArgumentList.Arguments.Count: 1 } call) continue;
                var name = access.Name.Identifier.ValueText;
                var arg = call.ArgumentList.Arguments[0].Expression;
                switch (name)
                {
                    case "addAll" or "removeAll" or "retainAll" or "containsAll" or "putAll":
                        if (arg is ObjectCreationExpressionSyntax || arg.IsKind(SyntaxKind.NullLiteralExpression)) continue;
                        if (Model().GetSymbolInfo(call).Symbol is not IMethodSymbol { IsStatic: false, Parameters.Length: 1 } method) continue;
                        var owner = method.ContainingType;
                        var param = method.Parameters[0].Type;
                        if (!Is(param, "List") && !Is(param, "Set") && !Is(param, "Map") && !(name == "containsAll" && param.Name == "IEnumerable")) continue;
                        if (Is(owner, "List") && name == "addAll") Wrap(arg, arg, "Items");
                        else if (Is(owner, "Set") && name != "putAll" || Is(owner, "Map") && name == "putAll") Wrap(arg, arg, "Argument");
                        continue;
                    case "deserializeUntyped":
                        if (Model().GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true } json && Is(json.ContainingType, "JSON"))
                            spans.Add((access.Name.SpanStart, access.Name.Span.Length, 0, "UserDeserializeUntyped"));
                        continue;
                    case "ToBoolean" or "ToInteger" when access.Expression.ToString() == "ApexBoxing":
                        if (arg is IdentifierNameSyntax id && Model().GetSymbolInfo(id).Symbol is ILocalSymbol { Type.SpecialType: SpecialType.System_Object } local && Literal(local, name))
                            spans.Add((access.SpanStart, access.Span.Length, 0, Rt + "Cast" + name[2..]));
                        continue;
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

    // Only locals that hold a literal are checked strictly, as OrgCCompat does for numbers.
    private static bool Literal(ILocalSymbol local, string cast)
    {
        if (local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: { } init } decl) return false;
        if (init is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Box" }, ArgumentList.Arguments.Count: 1 } box)
            init = box.ArgumentList.Arguments[0].Expression;
        if (init is not LiteralExpressionSyntax) return false;
        var kind = init.Kind();
        var wrong = cast == "ToBoolean"
            ? kind is SyntaxKind.NumericLiteralExpression or SyntaxKind.StringLiteralExpression
            : kind is SyntaxKind.TrueLiteralExpression or SyntaxKind.FalseLiteralExpression;
        if (!wrong) return false;
        var scope = decl.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();
        return scope != null && !scope.DescendantNodes().OfType<AssignmentExpressionSyntax>().Any(a => a.Left is IdentifierNameSyntax i && i.Identifier.ValueText == local.Name);
    }
}
