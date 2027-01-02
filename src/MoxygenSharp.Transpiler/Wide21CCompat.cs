using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Apex evaluates arithmetic between a Double and a fractional literal as Decimal arithmetic.
internal static class Wide21CCompat
{
    private const string Rt = "global::Apex.System.Wide21CCompat.";
    private static readonly Regex Plain = new(@"^(?:\d+\.\d+|\.\d+)[mM]?$", RegexOptions.Compiled);
    private static readonly Regex Bare = new(@"\d*\.\d+", RegexOptions.Compiled);
    private static readonly Regex Zero = new(@"-\s*\(?\s*0*\.0+\b", RegexOptions.Compiled);
    private static readonly Regex Suffixed = new(@"(?<![\w.])(\d*\.\d+)[mM]?[dD]\b", RegexOptions.Compiled);

    // Literals written with a d suffix stay Double operands.
    internal static string Mark(string code) => Suffixed.Replace(code, m =>
    {
        var before = code.AsSpan(0, m.Index).TrimEnd().TrimEnd('-').TrimEnd();
        var after = code.AsSpan(m.Index + m.Length).TrimStart();
        var operand = before.Length > 0 && "+-*/".Contains(before[^1]) || before.EndsWith("=") && before.Length > 1 && "+-*/".Contains(before[^2])
            || after.Length > 0 && "+-*/".Contains(after[0]);
        return operand ? m.Groups[1].Value + "e0d" : m.Value;
    });

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            var src = text.ToString();
            var zero = Zero.IsMatch(src);
            if (!zero && !(src.Contains("ApexDouble") || src.Contains("double")) || !Bare.IsMatch(src)) return;
            SemanticModel model = null;
            var changes = new List<TextChange>();
            var done = -1;
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node.SpanStart < done) continue;
                if (zero && node is PrefixUnaryExpressionSyntax u && u.IsKind(SyntaxKind.UnaryMinusExpression) &&
                    Strip(u.Operand) is LiteralExpressionSyntax { Token.Value: double z } l0 && z == 0 && Plain.IsMatch(l0.Token.Text))
                {
                    changes.Add(new TextChange(u.OperatorToken.Span, ""));
                    continue;
                }
                if (node is AssignmentExpressionSyntax a && a.Kind() is SyntaxKind.AddAssignmentExpression or SyntaxKind.SubtractAssignmentExpression or
                    SyntaxKind.MultiplyAssignmentExpression or SyntaxKind.DivideAssignmentExpression && a.Left is IdentifierNameSyntax && Bare.IsMatch(a.Right.ToString()))
                {
                    model ??= compilation.GetSemanticModel(tree);
                    if (Name(model.GetTypeInfo(a.Left).Type) is not ("ApexDouble" or "Double")) continue;
                    if (a.IsKind(SyntaxKind.DivideAssignmentExpression) && IsZero(model, a.Right)) continue;
                    var r = Build(model, a.Right, out var kind);
                    if (r == null || kind != Kind.Decimal) continue;
                    changes.Add(new TextChange(a.Span, $"{a.Left} = {Rt}Dbl({Rt}Dec({a.Left}) {a.OperatorToken.Text[0]} ({r}))"));
                    done = a.Span.End;
                    continue;
                }
                if (node is not BinaryExpressionSyntax b || !Arith(b)) continue;
                if (!Bare.IsMatch(src.Substring(b.SpanStart, b.Span.Length))) continue;
                if (b.Span.Length > 400) continue;
                model ??= compilation.GetSemanticModel(tree);
                if (model.GetTypeInfo(b).Type?.SpecialType != SpecialType.System_Double) continue;
                var top = Top(b);
                var target = Target(model, top);
                if (target == null) continue;
                var built = Build(model, b, out var k);
                if (built == null || k != Kind.Decimal) continue;
                changes.Add(new TextChange(b.Span, target == "double" ? $"{Rt}Dbl({built})" : $"({built})"));
                done = b.Span.End;
            }
            if (changes.Count > 0) edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    private enum Kind { Whole, Double, Decimal }

    private static bool IsZero(SemanticModel m, ExpressionSyntax e) => m.GetConstantValue(e) is { HasValue: true, Value: not null } c && Convert.ToDouble(c.Value, CultureInfo.InvariantCulture) == 0;

    private static string Build(SemanticModel m, ExpressionSyntax e, out Kind kind)
    {
        kind = Kind.Whole;
        switch (e)
        {
            case LiteralExpressionSyntax l when l.IsKind(SyntaxKind.NumericLiteralExpression):
                if (l.Token.Value is int or long) return l.Token.Text;
                if (l.Token.Value is not (double or decimal) || !Plain.IsMatch(l.Token.Text) || l.Token.Text.Length > 20) return null;
                kind = Kind.Decimal;
                return l.Token.Value is decimal ? l.Token.Text : l.Token.Text + "m";
            case ParenthesizedExpressionSyntax p:
                var inner = Build(m, p.Expression, out kind);
                return inner == null ? null : "(" + inner + ")";
            case PrefixUnaryExpressionSyntax u when u.IsKind(SyntaxKind.UnaryMinusExpression):
                var neg = Build(m, u.Operand, out kind);
                return neg == null ? null : "-(" + neg + ")";
            case BinaryExpressionSyntax b when Arith(b):
                if (b.IsKind(SyntaxKind.DivideExpression) && IsZero(m, b.Right)) return null;
                var left = Build(m, b.Left, out var lk);
                if (left == null) return null;
                var right = Build(m, b.Right, out var rk);
                if (right == null) return null;
                if (lk != Kind.Decimal && rk != Kind.Decimal)
                {
                    kind = lk == Kind.Double || rk == Kind.Double ? Kind.Double : Kind.Whole;
                    return e.ToString();
                }
                kind = Kind.Decimal;
                return $"{Dec(left, lk)} {b.OperatorToken.Text} {Dec(right, rk)}";
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToDecimal" } acc, ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax { Token.Value: decimal } }] } when acc.Expression.ToString().EndsWith("ApexBoxing"):
                kind = Kind.Decimal;
                return e.ToString();
            case BinaryExpressionSyntax or ConditionalExpressionSyntax or AssignmentExpressionSyntax or LiteralExpressionSyntax or CastExpressionSyntax:
                return null;
        }
        switch (Name(m.GetTypeInfo(e).Type))
        {
            case "ApexDouble" or "Double": kind = Kind.Double; return e.ToString();
            case "ApexInteger" or "ApexLong" or "Int32" or "Int64": return e.ToString();
        }
        return null;
    }

    private static string Dec(string s, Kind k) => k == Kind.Double ? $"{Rt}Dec({s})" : s;

    private static ExpressionSyntax Strip(ExpressionSyntax e)
    {
        while (e is ParenthesizedExpressionSyntax p) e = p.Expression;
        return e;
    }

    private static bool Arith(SyntaxNode n) => n is BinaryExpressionSyntax b && b.Kind() is SyntaxKind.AddExpression or
        SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression;

    private static ExpressionSyntax Top(ExpressionSyntax e)
    {
        while (e.Parent is ParenthesizedExpressionSyntax) e = (ExpressionSyntax)e.Parent;
        return e;
    }

    // Only contexts where a Decimal result is safe to substitute.
    private static string Target(SemanticModel m, ExpressionSyntax e)
    {
        ITypeSymbol t;
        switch (e.Parent)
        {
            case EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax d } } when !d.Type.IsVar:
            case EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax }:
            case ReturnStatementSyntax:
            case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression }:
                t = m.GetTypeInfo(e).ConvertedType;
                break;
            case InitializerExpressionSyntax i when i.IsKind(SyntaxKind.CollectionInitializerExpression):
                t = m.GetTypeInfo(e).ConvertedType;
                break;
            case BinaryExpressionSyntax cat when cat.IsKind(SyntaxKind.AddExpression) && m.GetTypeInfo(cat).Type?.SpecialType == SpecialType.System_String:
                return "decimal";
            case MemberAccessExpressionSyntax { Name.Identifier.ValueText: "setScale" or "toPlainString" or "stripTrailingZeros" or "scale" or "precision" or "divide" }:
                return "decimal";
            case ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax call }:
                var info = m.GetSymbolInfo(call);
                if ((info.Symbol ?? info.CandidateSymbols.FirstOrDefault()) is not IMethodSymbol s || s.IsGenericMethod) return null;
                switch (s.ContainingType.Name, s.Name)
                {
                    case ("ApexBoxing", "Box" or "ToDecimal") or ("ApexText", "ValueOf") or ("ApexInstanceOf", "Text") or ("JSON", "UserSerialize") or ("JSON", "UserSerializePretty"):
                        return "decimal";
                    case ("ApexMath", "round" or "roundToLong"): return "decimal";
                    case ("ApexMath", "abs" or "floor" or "ceil"):
                        return Target(m, Top(call)) is { } outer ? (outer == "double" ? "double" : "decimal") : null;
                }
                if (info.Symbol == null || !s.Locations.Any(l => l.IsInSource) || s.ContainingNamespace?.ToDisplayString() == "Apex.System") return null;
                t = m.GetTypeInfo(e).ConvertedType;
                break;
            default: return null;
        }
        if (t?.SpecialType == SpecialType.System_Object) return "decimal";
        return Name(t) switch { "ApexDecimal" or "Decimal" => "decimal", "ApexDouble" or "Double" => "double", _ => null };
    }

    private static string Name(ITypeSymbol t)
    {
        if (t == null) return null;
        if (t.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Double or SpecialType.System_Decimal) return t.Name;
        return t.ContainingNamespace?.ToDisplayString() == "Apex.System" ? t.Name : null;
    }
}
