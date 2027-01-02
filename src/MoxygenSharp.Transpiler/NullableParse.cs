using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Keeps the null result of Integer.valueOf(Object) and Double.valueOf(Object) wherever the consumer can hold null.
internal static class NullableParse
{
    private static bool Runtime(ISymbol s, string name) =>
        s is INamedTypeSymbol t && t.Name == name && t.ContainingNamespace?.ToDisplayString() == "Apex.System";

    private static bool Wrapper(ITypeSymbol t) =>
        t is { Name: "ApexInteger" or "ApexLong" or "ApexDouble" or "ApexDecimal" } && t.ContainingNamespace?.ToDisplayString() == "Apex.System";

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            if (!text.ToString().Contains("ApexParse.")) return;
            SemanticModel model = null;
            var changes = new List<TextChange>();
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not MemberAccessExpressionSyntax { Name.Identifier.Text: "Integer" or "Double" or "Decimal" } access
                    || !access.Expression.ToString().EndsWith("ApexParse") || call.ArgumentList.Arguments.Count != 1) continue;
                model ??= compilation.GetSemanticModel(tree);
                if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol method || !Runtime(method.ContainingType, "ApexParse")
                    || method.Parameters[0].Type.SpecialType != SpecialType.System_Object) continue;
                var arg = model.GetTypeInfo(call.ArgumentList.Arguments[0].Expression).Type;
                if (arg is { IsValueType: true } && arg.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T) continue;
                if (arg?.SpecialType == SpecialType.System_String || arg?.TypeKind == TypeKind.Dynamic) continue;
                if (access.Name.Identifier.Text == "Decimal" && !(arg?.Name is "ApexInteger" or "ApexLong" || arg is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } na && na.TypeArguments[0].SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64)) continue;

                ExpressionSyntax e = call;
                while (e.Parent is ParenthesizedExpressionSyntax p) e = p;
                var box = false;
                switch (e.Parent)
                {
                    case ReturnStatementSyntax or ArrowExpressionClauseSyntax or EqualsValueClauseSyntax:
                    case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } a when a.Right == e:
                    case InitializerExpressionSyntax { RawKind: (int)SyntaxKind.CollectionInitializerExpression }:
                        if (model.GetTypeInfo(e).ConvertedType is { SpecialType: SpecialType.System_Object } && e.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type.IsVar: true } } }) { box = true; break; }
                        if (!Wrapper(model.GetTypeInfo(e).ConvertedType)) continue;
                        break;
                    case ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax outer }:
                        if (model.GetSymbolInfo(outer).Symbol is IMethodSymbol { Name: "ToInteger" or "ToLong" or "ToDouble" or "ToDecimal" } conv
                            && Runtime(conv.ContainingType, "ApexBoxing")) break;
                        if (model.GetSymbolInfo(outer).Symbol is not IMethodSymbol callee || callee.IsGenericMethod
                            || callee.ContainingType.IsGenericType && callee.ContainingType.TypeArguments.Any(t => !Wrapper(t)) && !(callee.ContainingType.Name is "List" or "Map" or "Set" && callee.Name is "add" or "put" && callee.ContainingType.TypeArguments.Last().SpecialType == SpecialType.System_Object)) continue;
                        var target = model.GetTypeInfo(e).ConvertedType;
                        if (Wrapper(target)) break;
                        if (target?.SpecialType != SpecialType.System_Object || !Accepts(callee)) continue;
                        box = true;
                        break;
                    default:
                        continue;
                }
                var name = access.Name.Identifier;
                changes.Add(new TextChange(name.Span, name.Text + "OrNull"));
                if (box)
                {
                    changes.Add(new TextChange(new TextSpan(call.SpanStart, 0), "global::Apex.System.ApexBoxing.Box("));
                    changes.Add(new TextChange(new TextSpan(call.Span.End, 0), ")"));
                }
            }
            if (changes.Count > 0) edits.Add((tree, tree.WithChangedText(text.WithChanges(changes.OrderBy(c => c.Span.Start)))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    private static bool Accepts(IMethodSymbol m) => (m.ContainingType.Name, m.Name) switch
    {
        ("ApexStdlib", "Eq" or "Neq") => true,
        ("ApexText", "ValueOf") => true,
        ("JSON", "UserSerialize" or "UserSerializePretty") => true,
        ("List" or "Set", "add") or ("Map", "put") => true,
        ("Assert", "isNull" or "isNotNull") => true,
        ("ApexAssert", "areEqual" or "areNotEqual") => true,
        _ => m.Locations.Any(l => l.IsInSource) && m.ContainingNamespace?.ToDisplayString() != "Apex.System",
    };
}
