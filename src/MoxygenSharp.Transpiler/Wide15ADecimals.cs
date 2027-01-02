using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Keeps a Decimal's negative scale by routing expressions that may carry one through
// helpers that return the wrapper. Only compilations that can produce such a scale are touched.
internal static class Wide15ADecimals
{
    private const string Rt = "global::Apex.System.Wide15ADecimal.";
    private static readonly Regex Strong = new(@"stripTrailingZeros|setScale\(\s*-|divide\([^;\n]*,\s*-\d|""[^""\n]*?(?<![\w.])-?\d+(?:\.\d+)?[eE]\+?\d{1,2}(?![\w.])[^""\n]*""");

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var trees = compilation.SyntaxTrees.Where(isUser).ToList();
        if (!trees.Any(t => Strong.IsMatch(t.GetText().ToString()))) return compilation;
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(trees, tree =>
        {
            var text = tree.GetText();
            var s = text.ToString();
            if (!s.Contains("ApexDecimal") && !s.Contains("ApexParse.Decimal")) return;
            var w = new Walker(compilation.GetSemanticModel(tree), s);
            w.Visit(tree.GetRoot());
            if (w.Changes.Count == 0) return;
            var sb = new System.Text.StringBuilder(s);
            foreach (var c in w.Changes.OrderByDescending(c => c.Span.Start))
                sb.Remove(c.Span.Start, c.Span.Length).Insert(c.Span.Start, c.NewText);
            edits.Add((tree, tree.WithChangedText(SourceText.From(sb.ToString(), text.Encoding))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    private static bool IsDec(ITypeSymbol t) => t is { Name: "ApexDecimal" } && t.ContainingNamespace?.ToDisplayString() == "Apex.System";

    private static bool Numeric(ITypeSymbol t)
    {
        if (t == null) return false;
        if (t is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n) t = n.TypeArguments[0];
        return t.SpecialType is SpecialType.System_Decimal or SpecialType.System_Int32 or SpecialType.System_Int64 ||
            t.Name is "ApexDecimal" or "ApexInteger" or "ApexLong";
    }

    private sealed class Walker
    {
        private readonly SemanticModel m;
        private readonly string src;
        public readonly List<TextChange> Changes = new();
        public Walker(SemanticModel m, string src) { this.m = m; this.src = src; }

        public void Visit(SyntaxNode node)
        {
            if (node is AssignmentExpressionSyntax a && Compound(a) is { } c) { Changes.Add(new TextChange(a.Span, c)); return; }
            if (node is ExpressionSyntax e && Candidate(e) && Wanted(e) && Rewrite(e) is { } r)
            {
                ExpressionSyntax x = e;
                while (x.Parent is ParenthesizedExpressionSyntax p) x = p;
                if (m.GetTypeInfo(x).ConvertedType?.SpecialType == SpecialType.System_Object && x.Parent is not ArgumentSyntax) r = $"{Rt}Box({r})";
                Changes.Add(new TextChange(e.Span, r));
                return;
            }
            foreach (var ch in node.ChildNodes()) Visit(ch);
        }

        private static bool Candidate(ExpressionSyntax e) => e is InvocationExpressionSyntax or PrefixUnaryExpressionSyntax ||
            e is BinaryExpressionSyntax b && b.Kind() is SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression;

        private string Orig(SyntaxNode n) => src.Substring(n.SpanStart, n.Span.Length);

        // Text of a subtree with nested rewrites applied.
        private string Inner(SyntaxNode n)
        {
            var outer = Changes.Count;
            Visit(n);
            if (Changes.Count == outer) return Orig(n);
            var mine = Changes.GetRange(outer, Changes.Count - outer).OrderBy(c => c.Span.Start).ToList();
            Changes.RemoveRange(outer, mine.Count);
            var sb = new System.Text.StringBuilder();
            var at = n.SpanStart;
            foreach (var c in mine) { sb.Append(src, at, c.Span.Start - at).Append(c.NewText); at = c.Span.End; }
            return sb.Append(src, at, n.Span.End - at).ToString();
        }

        private string Operand(ExpressionSyntax e) =>
            e is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ToDecimal" } c, ArgumentList.Arguments.Count: 1 } conv &&
            c.Expression.ToString().EndsWith("ApexBoxing") && conv.ArgumentList.Arguments[0].Expression is var inner && Candidate(inner) && Rewrite(inner) is { } kept ? kept :
            Candidate(e) && Rewrite(e) is { } r ? r : e is ParenthesizedExpressionSyntax p ? "(" + Operand(p.Expression) + ")" : Inner(e);

        private string Compound(AssignmentExpressionSyntax a)
        {
            var op = a.Kind() switch
            {
                SyntaxKind.AddAssignmentExpression => "Add", SyntaxKind.SubtractAssignmentExpression => "Sub",
                SyntaxKind.MultiplyAssignmentExpression => "Mul", SyntaxKind.DivideAssignmentExpression => "Div", _ => null
            };
            if (op == null || a.Left is not IdentifierNameSyntax || !IsDec(m.GetTypeInfo(a.Left).Type) || !Numeric(m.GetTypeInfo(a.Right).Type)) return null;
            var l = Orig(a.Left);
            return $"{l} = {Rt}{op}({l}, {Operand(a.Right)})";
        }

        private bool Wanted(ExpressionSyntax e)
        {
            ExpressionSyntax x = e;
            while (x.Parent is ParenthesizedExpressionSyntax p) x = p;
            var info = m.GetTypeInfo(x);
            if (info.Type?.SpecialType != SpecialType.System_Decimal) return false;
            switch (x.Parent)
            {
                case ReturnStatementSyntax or ArrowExpressionClauseSyntax or EqualsValueClauseSyntax:
                case AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } a when a.Right == x:
                case InitializerExpressionSyntax { RawKind: (int)SyntaxKind.CollectionInitializerExpression }:
                    return IsDec(info.ConvertedType) || info.ConvertedType?.SpecialType == SpecialType.System_Object && x.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent: VariableDeclarationSyntax { Type.IsVar: true } } };
                case ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax outer }:
                    if (m.GetSymbolInfo(outer).Symbol is not IMethodSymbol callee || callee.IsGenericMethod) return false;
                    if (IsDec(info.ConvertedType)) return true;
                    return info.ConvertedType?.SpecialType == SpecialType.System_Object && (callee.ContainingType.Name, callee.Name) is
                        ("ApexText", "ValueOf") or ("ApexInstanceOf", "Text") or ("JSON", "UserSerialize") or ("JSON", "UserSerializePretty") or ("JSONGenerator", "writeNumber") or ("JSONGenerator", "writeNumberField") || callee.Locations.Any(l => l.IsInSource);
                case MemberAccessExpressionSyntax { Parent: InvocationExpressionSyntax call } ma when ma.Expression == x:
                    return ma.Name.Identifier.ValueText is "scale" or "precision" or "toString" &&
                        m.GetSymbolInfo(call).Symbol is IMethodSymbol { IsExtensionMethod: true };
            }
            return false;
        }

        private string Rewrite(ExpressionSyntax e)
        {
            if (m.GetTypeInfo(e).Type?.SpecialType != SpecialType.System_Decimal) return null;
            switch (e)
            {
                case PrefixUnaryExpressionSyntax u when u.IsKind(SyntaxKind.UnaryMinusExpression):
                    if (!Numeric(m.GetTypeInfo(u.Operand).Type)) return null;
                    return $"{Rt}Neg({Operand(u.Operand)})";
                case BinaryExpressionSyntax b:
                {
                    var op = b.Kind() switch
                    {
                        SyntaxKind.AddExpression => "Add", SyntaxKind.SubtractExpression => "Sub",
                        SyntaxKind.MultiplyExpression => "Mul", SyntaxKind.DivideExpression => "Div", _ => null
                    };
                    if (op == null || !Numeric(m.GetTypeInfo(b.Left).Type) || !Numeric(m.GetTypeInfo(b.Right).Type)) return null;
                    return $"{Rt}{op}({Operand(b.Left)}, {Operand(b.Right)})";
                }
                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax ma } call:
                {
                    var name = ma.Name.Identifier.ValueText;
                    if (name is not ("Decimal" or "setScale" or "divide" or "stripTrailingZeros" or "abs" or "pow" or "max" or "min")) return null;
                    if (m.GetSymbolInfo(call).Symbol is not IMethodSymbol s) return null;
                    var args = call.ArgumentList.Arguments;
                    if (args.Any(a => a.NameColon != null) || args.Count != s.Parameters.Length) return null;
                    string Args(Func<ExpressionSyntax, string> f) => string.Join(", ", args.Select(a => f(a.Expression)));
                    var owner = s.ContainingType.Name;
                    if (owner == "ApexParse" && name == "Decimal") return $"{Rt}Parse({Args(Inner)})";
                    if (owner is "ApexMath" or "Math")
                    {
                        if (name is not ("abs" or "max" or "min") || !args.All(a => Numeric(m.GetTypeInfo(a.Expression).Type))) return null;
                        return $"{Rt}{char.ToUpperInvariant(name[0])}{name[1..]}({Args(Operand)})";
                    }
                    if (!s.IsExtensionMethod || !Numeric(m.GetTypeInfo(ma.Expression).Type)) return null;
                    var fn = name switch { "setScale" => "SetScale", "divide" => "Divide", "stripTrailingZeros" => "Strip", "abs" => "Abs", "pow" => "Pow", _ => null };
                    if (fn == null) return null;
                    return $"{Rt}{fn}({Operand(ma.Expression)}{(args.Count > 0 ? ", " + Args(Inner) : "")})";
                }
            }
            return null;
        }
    }
}
