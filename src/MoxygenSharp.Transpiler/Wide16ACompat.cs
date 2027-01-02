using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

internal static class Wide16ACompat
{
    private const string Rt = "global::Apex.System.Wide16ACompat.";
    private static readonly Regex ValueOf = new(@"(?<![\w.])(?:System\s*\.\s*)?String\s*\.\s*valueOf\s*\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Generic = new(@"(?<![\w])(?:List|Set|Map|Iterable|Iterator|Comparable|Comparator)\s*<[\w\s.,<>]*?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Loose = new(@"[<>=!&|^~?]|\binstanceof\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // The upstream converter turns String.valueOf(x) into x.ToString(), which binds too tightly
    // when x is an operator expression.
    public static string Preprocess(string apex, string ns)
    {
        if (ns == "Moxygen" || apex == null) return apex;
        apex = MarkBreaks(apex);
        if (apex.IndexOf("valueof", StringComparison.OrdinalIgnoreCase) < 0) return apex;
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match call in ValueOf.Matches(m))
        {
            var open = call.Index + call.Length - 1;
            var close = SourceScanner.FindClose(m, open);
            if (close < 0) continue;
            var top = TopLevel(m.Substring(open + 1, close - open - 1));
            if (top == null || !Loose.IsMatch(top)) continue;
            edits.Add((open + 1, 0, "("));
            edits.Add((close, 0, ")"));
        }
        return SourceScanner.Apply(apex, edits);
    }

    private static string TopLevel(string s)
    {
        s = Generic.Replace(s, "G");
        var chars = s.ToCharArray();
        var depth = 0;
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c is '(' or '[' or '{') { depth++; chars[i] = 'g'; continue; }
            if (c is ')' or ']' or '}') { depth--; chars[i] = 'g'; continue; }
            if (depth > 0) { chars[i] = ' '; continue; }
            if (c == ',') return null;
            // A conditional is already grouped by the converter.
            if (c == '?' && !(i + 1 < chars.Length && chars[i + 1] is '.' or '?') && !(i > 0 && chars[i - 1] == '?')) return null;
        }
        return new string(chars);
    }

    private sealed class Edits
    {
        public readonly List<(int At, int Len, int Order, string Text)> Spans = new();
        public void Put(int at, int len, string text) => Spans.Add((at, len, 0, text));
        public void Before(SyntaxNode n, string text) => Spans.Add((n.SpanStart, 0, 1_000_000_000 - n.Span.Length, text));
        public void After(SyntaxNode n, string text) => Spans.Add((n.Span.End, 0, -1_000_000_000 + n.Span.Length, text));
        public SyntaxTree Apply(SyntaxTree tree) => tree.WithChangedText(tree.GetText().WithChanges(Spans.GroupBy(e => e.At).OrderBy(g => g.Key)
            .Select(g => new TextChange(new TextSpan(g.Key, g.Max(x => x.Len)), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))))));
    }

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        compilation = Pass(compilation, isUser, Jumps);
        return Pass(compilation, isUser, Expressions);
    }

    private static CSharpCompilation Pass(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser, Action<SyntaxTree, Func<SemanticModel>, Edits> pass)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        var c = compilation;
        Parallel.ForEach(c.SyntaxTrees.Where(isUser), tree =>
        {
            SemanticModel model = null;
            var e = new Edits();
            pass(tree, () => model ??= c.GetSemanticModel(tree), e);
            if (e.Spans.Count > 0) edits.Add((tree, e.Apply(tree)));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    // ---------- control flow ----------

    private static readonly Regex Flow = new(@"(?<![\w.])(switch\s+on\b|for\s*\(|while\s*\(|do\b|break\s*;)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // In Apex, break inside a switch leaves the enclosing loop. Each such break is marked here
    // so that it can be told apart from the breaks the converter adds.
    private static string MarkBreaks(string apex)
    {
        if (apex.IndexOf("switch", StringComparison.OrdinalIgnoreCase) < 0 || apex.IndexOf("break", StringComparison.OrdinalIgnoreCase) < 0) return apex;
        var m = SourceScanner.Mask(apex, false);
        var spans = new List<(int Start, int End, bool Switch)>();
        var breaks = new List<Match>();
        foreach (Match t in Flow.Matches(m))
        {
            var c = char.ToLowerInvariant(t.Value[0]);
            if (c == 'b') { breaks.Add(t); continue; }
            int body;
            if (c == 's')
            {
                body = m.IndexOf('{', t.Index);
                if (body < 0) continue;
            }
            else if (c == 'd') body = t.Index + t.Length;
            else
            {
                var close = SourceScanner.FindClose(m, t.Index + t.Length - 1);
                if (close < 0) continue;
                body = close + 1;
            }
            var end = StatementEnd(m, body);
            if (end > body) spans.Add((body, end, c == 's'));
        }
        var edits = new List<(int, int, string)>();
        foreach (var b in breaks)
        {
            var inner = spans.Where(s => s.Start <= b.Index && b.Index < s.End).OrderByDescending(s => s.Start).ToList();
            if (inner.Count > 1 && inner[0].Switch && inner.Any(s => !s.Switch))
                edits.Add((b.Index, b.Length, "{ Wide16ACompat.LeaveLoop(); break; }"));
        }
        return SourceScanner.Apply(apex, edits);
    }

    private static int StatementEnd(string m, int i)
    {
        i = SourceScanner.NextNonSpace(m, i);
        if (i >= m.Length) return -1;
        if (m[i] == '{') return SourceScanner.FindClose(m, i);
        if (m[i] == ';') return i;
        for (var k = i; k < m.Length; k++)
        {
            if (m[k] is '(' or '[') { k = SourceScanner.FindClose(m, k); if (k < 0) return -1; continue; }
            if (m[k] == ';') return k;
            if (m[k] == '}') return -1;
            if (m[k] == '{')
            {
                var close = SourceScanner.FindClose(m, k);
                if (close < 0) return -1;
                var next = SourceScanner.NextNonSpace(m, close + 1);
                if (next < m.Length && m[next] is ';' or ')' or '.' or ',') { k = close; continue; }
                if (string.Compare(m, next, "else", 0, 4, StringComparison.OrdinalIgnoreCase) == 0) { k = next + 3; continue; }
                return close;
            }
        }
        return -1;
    }

    private static bool IsLoop(SyntaxNode n) => n is ForStatementSyntax or CommonForEachStatementSyntax or WhileStatementSyntax or DoStatementSyntax;

    private static void Jumps(SyntaxTree tree, Func<SemanticModel> model, Edits e)
    {
        if (!tree.GetText().ToString().Contains("LeaveLoop()")) return;
        var loops = new HashSet<SyntaxNode>();
        foreach (var mark in tree.GetRoot().DescendantNodes().OfType<ExpressionStatementSyntax>())
        {
            if (!mark.Expression.ToString().EndsWith("Wide16ACompat.LeaveLoop()")) continue;
            if (mark.Parent is not BlockSyntax { Statements.Count: 2 } block || block.Statements[1] is not BreakStatementSyntax b) continue;
            var loop = b.Ancestors().FirstOrDefault(p => IsLoop(p) || p is FinallyClauseSyntax or AnonymousFunctionExpressionSyntax or MemberDeclarationSyntax);
            if (!IsLoop(loop)) continue;
            var label = "moxygenBreak" + loop.SpanStart;
            if (loops.Add(loop))
            {
                var bare = loop.Parent is not (BlockSyntax or SwitchSectionSyntax or GlobalStatementSyntax);
                if (bare) e.Before(loop, "{ ");
                e.After(loop, $" {label}: ;" + (bare ? " }" : ""));
            }
            e.Put(block.SpanStart, block.Span.Length, $"goto {label};");
        }
    }

    // ---------- expressions ----------

    private static bool Is(ITypeSymbol t, string name) =>
        t is INamedTypeSymbol n && n.Name == name && n.ContainingNamespace?.ToDisplayString() == "Apex.System";

    private static ITypeSymbol NullableOf(ITypeSymbol t) =>
        t is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n ? n.TypeArguments[0] : null;

    private static bool IsNumber(ITypeSymbol t) => t?.SpecialType is SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Decimal or SpecialType.System_Double;

    private static bool IsRecord(ITypeSymbol t)
    {
        for (; t != null; t = t.BaseType) if (Is(t, "SObject")) return true;
        return false;
    }

    private static ExpressionSyntax Bare(ExpressionSyntax x)
    {
        while (x is ParenthesizedExpressionSyntax p) x = p.Expression;
        return x;
    }

    private static void Expressions(SyntaxTree tree, Func<SemanticModel> model, Edits e)
    {
        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            switch (node)
            {
                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access, ArgumentList.Arguments.Count: 1 } call:
                    Call(call, access, model, e);
                    break;
                case AssignmentExpressionSyntax a when a.Kind() is SyntaxKind.AddAssignmentExpression or SyntaxKind.SubtractAssignmentExpression
                    or SyntaxKind.MultiplyAssignmentExpression or SyntaxKind.DivideAssignmentExpression:
                    if (a.Parent is ExpressionStatementSyntax && IsField(a.Left, model))
                    {
                        e.Put(a.OperatorToken.SpanStart, a.OperatorToken.Span.Length, $"= {Rt}Need({a.Left}) {a.OperatorToken.Text[0]} (");
                        e.After(a.Right, ")");
                    }
                    break;
                case PostfixUnaryExpressionSyntax u when u.Kind() is SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression:
                    Step(u, u.Operand, u.OperatorToken.Text[0], model, e);
                    break;
                case PrefixUnaryExpressionSyntax u when u.Kind() is SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression:
                    Step(u, u.Operand, u.OperatorToken.Text[0], model, e);
                    break;
            }
        }
    }

    private static void Step(ExpressionSyntax whole, ExpressionSyntax operand, char op, Func<SemanticModel> model, Edits e)
    {
        if (whole.Parent is ExpressionStatementSyntax && IsField(operand, model))
            e.Put(whole.SpanStart, whole.Span.Length, $"{operand} = {Rt}Need({operand}) {op} 1");
    }

    // Only receivers that are safe to evaluate twice.
    private static bool IsField(ExpressionSyntax x, Func<SemanticModel> model) =>
        x is MemberAccessExpressionSyntax { Expression: var r } && Pure(r) &&
        IsNumber(NullableOf(model().GetTypeInfo(x).Type)) &&
        model().GetSymbolInfo(x).Symbol is IPropertySymbol { IsStatic: false } p && IsRecord(p.ContainingType);

    private static bool Pure(ExpressionSyntax x) => x switch
    {
        IdentifierNameSyntax or ThisExpressionSyntax => true,
        MemberAccessExpressionSyntax m => Pure(m.Expression),
        ElementAccessExpressionSyntax { ArgumentList.Arguments.Count: 1 } el => Pure(el.Expression) && el.ArgumentList.Arguments[0].Expression is IdentifierNameSyntax or LiteralExpressionSyntax,
        _ => false
    };

    private static void Call(InvocationExpressionSyntax call, MemberAccessExpressionSyntax access, Func<SemanticModel> model, Edits e)
    {
        var name = access.Name.Identifier.ValueText;
        if (name is not ("Value" or "Truth" or "Through" or "ToInteger" or "ToLong" or "ToDecimal" or "ToDouble" or "CastInteger" or "CastLong")) return;
        var owner = access.Expression.ToString();
        var arg = call.ArgumentList.Arguments[0].Expression;
        switch (name)
        {
            case "Value" or "Truth":
                if (!(owner.EndsWith("ApexNullSafe") || owner.EndsWith("ApexBoxing")) || Bare(arg) is not ConditionalAccessExpressionSyntax) return;
                if (model().GetTypeInfo(arg).Type is var ct && NullableOf(ct)?.SpecialType != SpecialType.System_Boolean && ct?.Name != "ApexBoolean") return;
                if (owner.EndsWith("ApexNullSafe") && call.Parent is not (IfStatementSyntax or WhileStatementSyntax)) return;
                e.Put(access.SpanStart, access.Span.Length, Rt + "Cond");
                return;
            case "Through":
                if (owner.EndsWith("RelationshipAccess") && call.Parent is ConditionalAccessExpressionSyntax c && c.Expression == call &&
                    model().GetTypeInfo(arg).Type is { } t && IsRecord(t))
                {
                    e.Put(call.SpanStart, arg.SpanStart - call.SpanStart, "(");
                    e.Put(arg.Span.End, call.Span.End - arg.Span.End, ")");
                }
                return;
        }
        if (Bare(arg) is not IdentifierNameSyntax id) return;
        var target = (owner, name) switch
        {
            ("ApexBoxing", _) => "Cast" + name[2..],
            ("ApexUnbox", "ToDecimal") => "UnboxDecimal",
            ("ApexUnbox", "ToInt") => null,
            (_, "CastInteger" or "CastLong") when owner.EndsWith("OrgCCompat") => name,
            _ => null
        };
        if (target == null) return;
        if (model().GetSymbolInfo(id).Symbol is ILocalSymbol { Type.SpecialType: SpecialType.System_Object } local && Known(model(), local))
            e.Put(access.SpanStart, access.Span.Length, Rt + target);
    }

    // Strict casts apply only where the value's origin is known, since values read from records
    // or queries can carry another CLR type here than on the org.
    private static bool Known(SemanticModel model, ILocalSymbol local)
    {
        if (local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: { } init } decl) return false;
        init = Bare(init);
        if (init is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Box" }, ArgumentList.Arguments.Count: 1 } box)
            init = Bare(box.ArgumentList.Arguments[0].Expression);
        if (init is PrefixUnaryExpressionSyntax u && u.IsKind(SyntaxKind.UnaryMinusExpression)) init = u.Operand;
        var known = init switch
        {
            LiteralExpressionSyntax l => l.Kind() is SyntaxKind.NumericLiteralExpression or SyntaxKind.StringLiteralExpression or SyntaxKind.TrueLiteralExpression or SyntaxKind.FalseLiteralExpression,
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax a } =>
                a.Expression.ToString().EndsWith("ApexParse") && a.Name.Identifier.ValueText is "Integer" or "Long" or "Decimal" or "Double" ||
                a.Name.Identifier.ValueText == "valueOf" && a.Expression.ToString() is "Integer" or "Long" or "Decimal" or "Double",
            IdentifierNameSyntax or MemberAccessExpressionSyntax => model.GetSymbolInfo(init).Symbol switch
            {
                IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } => true,
                ILocalSymbol or IParameterSymbol => model.GetTypeInfo(init).Type is { } t && (IsNumber(t) || t.SpecialType is SpecialType.System_Boolean ||
                    t.Name is "ApexInteger" or "ApexLong" or "ApexDouble" or "ApexDecimal" or "ApexBoolean"),
                _ => false
            },
            _ => false
        };
        if (!known) return false;
        var scope = decl.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();
        return scope != null && !scope.DescendantNodes().OfType<AssignmentExpressionSyntax>().Any(a => a.Left is IdentifierNameSyntax i && i.Identifier.ValueText == local.Name);
    }
}
