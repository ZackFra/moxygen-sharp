using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Keeps the Apex-level shape of arguments that conversion to a primitive would lose.
internal static class Wide22CCompat
{
    private const string Rt = "global::Apex.System.Wide22CCompat.";

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var src = text.ToString();
            var divide = src.Contains(".divide(") && src.Contains("ApexDecimal");
            var search = (src.Contains(".contains(") || src.Contains(".indexOf(")) && (src.Contains("List<Apex") || src.Contains("List<global::Apex.System.Apex"));
            var text2 = src.Contains(".toString()") && src.Contains("?");
            if (!divide && !search && !text2) return;
            SemanticModel model = null;
            var changes = new List<(int At, int Len, string Text)>();
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (call.Expression is not MemberAccessExpressionSyntax ma) continue;
                var name = ma.Name.Identifier.ValueText;
                var args = call.ArgumentList.Arguments;
                if (name == "divide" && args.Count is 2 or 3)
                {
                    if (args[0].Expression is LiteralExpressionSyntax a0 && !a0.IsKind(SyntaxKind.NullLiteralExpression) &&
                        args[1].Expression is LiteralExpressionSyntax a1 && !a1.IsKind(SyntaxKind.NullLiteralExpression)) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    var self = Name(model.GetTypeInfo(ma.Expression).Type);
                    if (self is not ("ApexDecimal" or "Decimal") || model.GetTypeInfo(ma.Expression).Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) continue;
                    var info = model.GetSymbolInfo(call);
                    var callee = (info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) as IMethodSymbol;
                    if (callee == null || !callee.IsExtensionMethod || callee.Locations.Any(l => l.IsInSource)) continue;
                    var pre = self == "ApexDecimal" && ma.Expression is IdentifierNameSyntax ? ma.Expression + ", " : "";
                    Wrap(model, args[0].Expression, "Divisor", pre, changes);
                    Wrap(model, args[1].Expression, "Scale", pre, changes);
                }
                else if (text2 && name == "toString" && args.Count == 0)
                {
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetTypeInfo(ma.Expression).Type is not INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nt ||
                        nt.TypeArguments[0] is not { TypeKind: TypeKind.Enum } en || en.Name == "AccessLevel") continue;
                    if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol { ContainingType.Name: "ObjectExtensions" }) continue;
                    changes.Add((ma.Expression.SpanStart, 0, $"global::Apex.System.Wide22CLanguage.EnumText<{en.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}>("));
                    changes.Add((ma.Expression.Span.End, call.ArgumentList.OpenParenToken.Span.End - ma.Expression.Span.End, ""));
                }
                else if (search && name is "contains" or "indexOf" && args.Count == 1)
                {
                    model ??= compilation.GetSemanticModel(tree);
                    var arg = Rank(model.GetTypeInfo(args[0].Expression).Type);
                    if (arg == 0) continue;
                    if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol { IsExtensionMethod: false } s || s.ContainingType.Name != "List" ||
                        s.ContainingType.TypeArguments.Length != 1 || !Other(Name(s.ContainingType.TypeArguments[0]), arg) ||
                        s.ContainingNamespace?.ToDisplayString() != "Apex.System") continue;
                    var fn = name == "contains" ? "Contains" : "IndexOf";
                    changes.Add((ma.Expression.SpanStart, 0, $"{Rt}{fn}("));
                    changes.Add((ma.Expression.Span.End, args[0].SpanStart - ma.Expression.Span.End, ", "));
                }
            }
            if (changes.Count == 0) return;
            var sb = new System.Text.StringBuilder();
            var at = 0;
            foreach (var c in changes.Select((c, i) => (c, i)).OrderBy(x => x.c.At).ThenBy(x => x.c.Text == ")" ? 0 : 1).ThenBy(x => x.i).Select(x => x.c))
            {
                sb.Append(src, at, c.At - at).Append(c.Text);
                at = c.At + c.Len;
            }
            sb.Append(src, at, src.Length - at);
            edits.Add((tree, tree.WithChangedText(SourceText.From(sb.ToString(), text.Encoding))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    private static void Wrap(SemanticModel m, ExpressionSyntax e, string fn, string pre, List<(int, int, string)> changes)
    {
        if (e is LiteralExpressionSyntax l)
        {
            if (l.IsKind(SyntaxKind.NullLiteralExpression)) changes.Add((e.SpanStart, e.Span.Length, $"{Rt}{fn}({pre}null)"));
            return;
        }
        var type = m.GetTypeInfo(e).Type;
        if (type?.IsValueType != false) return;
        var t = Name(type);
        if (fn == "Scale" ? t != "ApexInteger" : t is not ("ApexDecimal" or "ApexInteger" or "ApexLong" or "ApexDouble")) return;
        changes.Add((e.SpanStart, 0, $"{Rt}{fn}({pre}"));
        changes.Add((e.Span.End, 0, ")"));
    }

    private static int Rank(ITypeSymbol t) => Name(t) switch
    {
        "ApexInteger" or "Int32" => 1, "ApexLong" or "Int64" => 2, "ApexDouble" or "Double" => 3, "ApexDecimal" or "Decimal" => 4, _ => 0
    };

    private static bool Other(string element, int arg) => element switch
    {
        "ApexDecimal" => arg is 1 or 2 or 3, "ApexDouble" => arg is 1 or 2 or 4, "ApexLong" => arg == 1, _ => false
    };

    private static string Name(ITypeSymbol t)
    {
        if (t == null) return null;
        if (t is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n) t = n.TypeArguments[0];
        if (t.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Decimal or SpecialType.System_Double) return t.Name;
        return t.ContainingNamespace?.ToDisplayString() == "Apex.System" ? t.Name : null;
    }
}
