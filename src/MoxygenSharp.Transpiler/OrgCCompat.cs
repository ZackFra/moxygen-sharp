using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Type-directed rewrites for standard library behavior observed on a Salesforce org.
internal static class OrgCCompat
{
    private const string Rt = "global::Apex.System.";

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var source = text.ToString();
            var jdk = source.Contains(Wide14MCompat.Marker);
            if (!jdk && !source.Contains("format(") && !source.Contains("oString(") && !source.Contains(" is ") && !source.Contains("\"is") && !source.Contains(")is ") && !source.Contains("]is ") &&
                !source.Contains("ApexBoxing.ToInteger(") && !source.Contains("ApexBoxing.ToLong(")) return;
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
                if (node is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.IsExpression))
                {
                    var fn = b.Right.ToString() switch
                    {
                        "long" => "IsLong",
                        "decimal" => "IsDecimal",
                        "double" => "IsDouble",
                        "ID" or "global::Apex.System.ID" or "Apex.System.ID" => "IsId",
                        _ => null
                    };
                    if (fn == null) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetTypeInfo(b.Left).Type is var left && (left?.SpecialType == SpecialType.System_Object || Wide7CCompat.TextTestedAsId(fn, left))) Wrap(b, b.Left, "ApexInstanceOf." + fn);
                    continue;
                }
                if (node is not InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call) continue;
                var name = access.Name.Identifier.ValueText;
                var args = call.ArgumentList.Arguments;
                if (args.Count == 1 && name is "ToInteger" or "ToLong" && access.Expression.ToString() == "ApexBoxing")
                {
                    if (args[0].Expression is not IdentifierNameSyntax id) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetSymbolInfo(id).Symbol is ILocalSymbol { Type.SpecialType: SpecialType.System_Object } local && PlainInitializer(model, local))
                        spans.Add((access.SpanStart, access.Span.Length, 0, Rt + "OrgCCompat.Cast" + name[2..]));
                    continue;
                }
                if (jdk && args.Count == 1 && name == "parse" && access.Expression.ToString().EndsWith("Datetime"))
                {
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: true, ContainingType.Name: "Datetime" })
                        spans.Add((access.SpanStart, access.Span.Length, 0, Rt + "Wide14MCompat.ParseLegacyDatetime"));
                    continue;
                }
                if (jdk && args.Count == 0 && name == "formatLong")
                {
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: false, ContainingType.Name: "Datetime" })
                        Wrap(call, access.Expression, "Wide14MCompat.LegacyDatetimeLongText");
                    continue;
                }
                if (args.Count != 0 || name is not ("format" or "toString" or "ToString")) continue;
                if (access.Expression is BaseExpressionSyntax) continue;
                model ??= compilation.GetSemanticModel(tree);
                if (model.GetSymbolInfo(call).Symbol is not IMethodSymbol { IsStatic: false } method) continue;
                var owner = method.ContainingType;
                if (owner.ContainingNamespace?.ToDisplayString() != "Apex.System" && name != "ToString") continue;
                switch (name)
                {
                    case "format" when owner.Name == "Date":
                        Wrap(call, access.Expression, "OrgCCompat.DateText");
                        break;
                    case "format" when owner.Name == "Datetime":
                        Wrap(call, access.Expression, jdk ? "Wide14MCompat.LegacyDatetimeText" : "Wide14MCompat.DatetimeText");
                        break;
                    case "toString" when owner.Name is "List" or "Set" or "Map":
                        Wrap(call, access.Expression, "OrgCCompat.CollectionText");
                        break;
                    case "ToString":
                        var receiver = model.GetTypeInfo(access.Expression).Type;
                        if (receiver == null || call.Ancestors().Any(a => a is AttributeSyntax)) break;
                        if (receiver.SpecialType is SpecialType.System_Double or SpecialType.System_Decimal or SpecialType.System_Boolean ||
                            receiver.ContainingNamespace?.ToDisplayString() == "Apex.System" && receiver.Name is "ApexDouble" or "ApexDecimal")
                            Wrap(call, access.Expression, "ApexText.ValueOf");
                        break;
                }
            }
            if (spans.Count == 0) return;
            var changes = new List<TextChange>();
            foreach (var g in spans.GroupBy(e => e.At).OrderBy(g => g.Key))
                changes.Add(new TextChange(new TextSpan(g.Key, g.Max(e => e.Len)), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))));
            edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    // Only locals filled from a literal or a numeric variable are checked strictly. Values read
    // from records or queries can carry a wider CLR type here than they have on the org.
    private static bool PlainInitializer(SemanticModel model, ILocalSymbol local)
    {
        if (local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: { } init } decl) return false;
        if (init is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Box" }, ArgumentList.Arguments.Count: 1 } box)
            init = box.ArgumentList.Arguments[0].Expression;
        while (init is ParenthesizedExpressionSyntax p) init = p.Expression;
        if (init is PrefixUnaryExpressionSyntax u && u.IsKind(SyntaxKind.UnaryMinusExpression)) init = u.Operand;
        var plain = init is LiteralExpressionSyntax l && l.IsKind(SyntaxKind.NumericLiteralExpression) ||
            init is IdentifierNameSyntax && model.GetSymbolInfo(init).Symbol is ILocalSymbol or IParameterSymbol &&
            model.GetTypeInfo(init).Type is { } t && (t.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Double or SpecialType.System_Decimal ||
                t.Name is "ApexInteger" or "ApexLong" or "ApexDouble" or "ApexDecimal");
        if (!plain) return false;
        var scope = decl.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();
        return scope != null && !scope.DescendantNodes().OfType<AssignmentExpressionSyntax>().Any(a => a.Left is IdentifierNameSyntax i && i.Identifier.ValueText == local.Name);
    }
}
