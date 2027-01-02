using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Type-directed fixes for numeric literals and casts.
internal static class Wide19CCompat
{
    private const string Rt = "global::Apex.System.";
    private static readonly Regex Plain = new(@"^(?:\d+\.\d+|\.\d+)$", RegexOptions.Compiled);
    private static readonly Regex Bare = new(@"\d*\.\d+(?![\w.])", RegexOptions.Compiled);

    // Apex reads fractional literals passed to these Math methods as Decimal.
    internal static bool KeepsDecimal(string code, int start, string name) =>
        name is "floor" or "ceil" or "round" or "roundToLong" && start >= 5 && string.CompareOrdinal(code, start - 5, "Math.", 0, 5) == 0;

    // A compound assignment reports its conversion error on the whole expression.
    internal static ExpressionSyntax CompoundTarget(ExpressionSyntax expr) =>
        expr is AssignmentExpressionSyntax a && Compound(a) ? a.Right : expr;

    private static bool Compound(AssignmentExpressionSyntax a) => a.Kind() is SyntaxKind.AddAssignmentExpression or
        SyntaxKind.SubtractAssignmentExpression or SyntaxKind.MultiplyAssignmentExpression or SyntaxKind.DivideAssignmentExpression;

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var src = text.ToString();
            var literals = Bare.IsMatch(src);
            var casts = src.Contains("(object)") && (src.Contains("ApexBoxing.ToInteger(") || src.Contains("ApexBoxing.ToLong("));
            if (!literals && !casts) return;
            SemanticModel model = null;
            var changes = new Dictionary<int, TextChange>();
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (literals && node is LiteralExpressionSyntax lit && lit.Token.Value is double && Plain.IsMatch(lit.Token.Text))
                {
                    var top = Top(lit);
                    if (!Slot(top)) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    if (!IntoDecimal(model, top)) continue;
                    var found = new List<LiteralExpressionSyntax>();
                    if (!Collect(model, top, found)) continue;
                    foreach (var f in found) changes[f.Span.End] = new TextChange(new TextSpan(f.Span.End, 0), "m");
                }
                else if (casts && node is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToInteger" or "ToLong" } access, ArgumentList.Arguments.Count: 1 } call
                    && access.Expression.ToString() == "ApexBoxing"
                    && Strip(call.ArgumentList.Arguments[0].Expression) is CastExpressionSyntax cast && cast.Type.ToString() == "object")
                {
                    var inner = Strip(cast.Expression);
                    model ??= compilation.GetSemanticModel(tree);
                    if (inner is LiteralExpressionSyntax || inner is IdentifierNameSyntax && model.GetSymbolInfo(inner).Symbol is ILocalSymbol or IParameterSymbol)
                        if (Number(model.GetTypeInfo(inner).Type))
                            changes[access.SpanStart] = new TextChange(access.Span, Rt + "OrgCCompat.Cast" + access.Name.Identifier.ValueText[2..]);
                }
            }
            if (changes.Count > 0) edits.Add((tree, tree.WithChangedText(text.WithChanges(changes.Values.OrderBy(c => c.Span.Start)))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    private static ExpressionSyntax Strip(ExpressionSyntax e)
    {
        while (e is ParenthesizedExpressionSyntax p) e = p.Expression;
        return e;
    }

    private static bool Arith(SyntaxNode n) => n is BinaryExpressionSyntax b && (b.Kind() is SyntaxKind.AddExpression or
        SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression || b.IsKind(SyntaxKind.CoalesceExpression));

    private static ExpressionSyntax Top(ExpressionSyntax e)
    {
        while (e.Parent is ParenthesizedExpressionSyntax || Arith(e.Parent) ||
            e.Parent is PrefixUnaryExpressionSyntax u && u.IsKind(SyntaxKind.UnaryMinusExpression) ||
            e.Parent is ConditionalExpressionSyntax c && c.Condition != e)
            e = (ExpressionSyntax)e.Parent;
        return e;
    }

    private static bool Slot(ExpressionSyntax e) => e.Parent switch
    {
        EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax d } } => !d.Type.IsVar,
        EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax } => true,
        ReturnStatementSyntax or ArrowExpressionClauseSyntax => true,
        AssignmentExpressionSyntax a => a.Right == e && (a.IsKind(SyntaxKind.SimpleAssignmentExpression) || Compound(a)),
        InitializerExpressionSyntax i => i.IsKind(SyntaxKind.CollectionInitializerExpression) || i.IsKind(SyntaxKind.ComplexElementInitializerExpression),
        ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax } => true,
        _ => false
    };

    private static bool IntoDecimal(SemanticModel m, ExpressionSyntax e)
    {
        if (e.Parent is AssignmentExpressionSyntax a) return IsDecimal(m.GetTypeInfo(a.Left).Type);
        if (e.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call })
        {
            if (m.GetSymbolInfo(call).Symbol is not IMethodSymbol s) return false;
            if (s.ContainingType.Name == "ApexBoxing" && s.Name == "Box") return IntoObject(m, call);
            if (s.IsGenericMethod) return false;
            if (s.ContainingType.Name == "ApexBoxing" && s.Name == "ToDecimal") return true;
            if (s.ContainingType.Name == "ApexMath" && s.Name is "floor" or "ceil" or "round" or "roundToLong" or "min" or "max")
            {
                var args = call.ArgumentList.Arguments.Select(x => x.Expression).ToList();
                if (s.Name is "round" or "roundToLong") return Collect(m, e, new List<LiteralExpressionSyntax>());
                var top = Top(call);
                if (Slot(top) && IntoDecimal(m, top)) return args.All(x => Collect(m, x, new List<LiteralExpressionSyntax>()));
                if (top != call || !IntoObject(m, call)) return false;
                return args.All(x => Collect(m, x, new List<LiteralExpressionSyntax>()));
            }
            if ((s.ContainingType.Name, s.Name) is ("ApexText", "ValueOf") or ("JSON", "UserSerialize") or ("JSON", "UserSerializePretty")) return true;
            if (!User(s)) return false;
        }
        var target = m.GetTypeInfo(e).ConvertedType;
        return IsDecimal(target) || target?.SpecialType == SpecialType.System_Object && IntoObject(m, e);
    }

    private static bool User(IMethodSymbol s) => s.Locations.Any(l => l.IsInSource) && s.ContainingNamespace?.ToDisplayString() != "Apex.System";

    // Contexts where the value is only observed, so a Decimal result cannot break compilation.
    private static bool IntoObject(SemanticModel m, ExpressionSyntax e)
    {
        switch (e.Parent)
        {
            case ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call }:
                if (m.GetSymbolInfo(call).Symbol is not IMethodSymbol s) return false;
                if (s.ContainingType.Name == "ApexBoxing" && s.Name == "Box") return IntoObject(m, call);
                if (s.IsGenericMethod) return false;
                return m.GetTypeInfo(e).ConvertedType?.SpecialType == SpecialType.System_Object &&
                    (User(s) || (s.ContainingType.Name, s.Name) is ("ApexText", "ValueOf") or ("JSON", "UserSerialize") or ("JSON", "UserSerializePretty"));
            case EqualsValueClauseSyntax or ReturnStatementSyntax or AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression }:
                return Slot(e) && m.GetTypeInfo(e).ConvertedType?.SpecialType == SpecialType.System_Object;
        }
        return false;
    }

    private static bool IsDecimal(ITypeSymbol t) => Name(t) is "ApexDecimal" or "Decimal";

    private static bool Number(ITypeSymbol t) => Name(t) is "ApexInteger" or "ApexLong" or "ApexDouble" or "ApexDecimal" or "Int32" or "Int64" or "Double" or "Decimal";

    private static string Name(ITypeSymbol t)
    {
        if (t is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n) t = n.TypeArguments[0];
        if (t == null) return null;
        if (t.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Double or SpecialType.System_Decimal) return t.Name;
        return t.ContainingNamespace?.ToDisplayString() == "Apex.System" ? t.Name : null;
    }

    // Only expressions built from literals and non-Double numbers become Decimal arithmetic.
    private static bool Collect(SemanticModel m, ExpressionSyntax e, List<LiteralExpressionSyntax> found)
    {
        switch (e)
        {
            case LiteralExpressionSyntax l when l.IsKind(SyntaxKind.NumericLiteralExpression):
                if (l.Token.Value is int or long or uint or ulong or decimal) return true;
                if (l.Token.Value is not double || !Plain.IsMatch(l.Token.Text) || l.Token.Text.Length > 28) return false;
                found.Add(l);
                return true;
            case ParenthesizedExpressionSyntax p: return Collect(m, p.Expression, found);
            case PrefixUnaryExpressionSyntax u when u.IsKind(SyntaxKind.UnaryMinusExpression): return Collect(m, u.Operand, found);
            case ConditionalExpressionSyntax c: return Collect(m, c.WhenTrue, found) && Collect(m, c.WhenFalse, found);
            case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.DivideExpression) && m.GetConstantValue(b.Right) is { HasValue: true } z && Convert.ToDouble(z.Value) == 0: return false;
            case BinaryExpressionSyntax b when Arith(b): return Collect(m, b.Left, found) && Collect(m, b.Right, found);
        }
        return Name(m.GetTypeInfo(e).Type) is "ApexInteger" or "ApexLong" or "ApexDecimal" or "Int32" or "Int64" or "Decimal";
    }
}
