using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Casts and operator edge cases observed on a Salesforce org.
internal static class Wide23CCompat
{
    private const string Sys = "global::Apex.System.";
    private const string Rt = Sys + "Wide23CCompat.";
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private const string Type = @"(?:System\s*\.\s*)?(?:String|Id|Object|Date|Datetime|Time|Blob|Boolean|Integer|Long|Decimal|Double)";
    private static readonly Regex Chain = new(@"(?<![\w.])\(\s*(" + Type + @")\s*\)\s*(?=\(\s*" + Type + @"\s*\)\s*[-+~!])", I);
    private static readonly Regex One = new(@"\G\(\s*" + Type + @"\s*\)\s*", I);
    private static readonly Regex Plus = new(@"(?<![\w.])\(\s*(?:Integer|Long|Decimal|Double)\s*\)\s*(?=\+\s*[\w(])", I);
    private static readonly Regex NullLeft = new(@"(?<![\w.?])null(?:\s*\?\?(?!\?)\s*null)*\s*\?\?(?!\?)", I);

    // ---------- Apex source ----------

    public static string Preprocess(string apex, string ns)
    {
        if (ns == "Moxygen" || string.IsNullOrEmpty(apex)) return apex;
        var chain = Chain.IsMatch(apex);
        var plus = Plus.IsMatch(apex);
        var none = NullLeft.IsMatch(apex);
        if (!chain && !plus && !none) return apex;
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int At, int Len, int Order, string Text)>();
        void Wrap(int s, int e)
        {
            edits.Add((s, 0, 1_000_000_000 - (e - s), "("));
            edits.Add((e, 0, -1_000_000_000 + (e - s), ")"));
        }
        if (chain)
            foreach (Match c in Chain.Matches(m))
            {
                if (Keyword(m, c.Index)) continue;
                var s = c.Index + c.Length;
                var e = Operand(m, s);
                if (e > s) Wrap(s, e);
            }
        if (plus)
            foreach (Match c in Plus.Matches(m))
            {
                var s = c.Index + c.Length;
                var e = Operand(m, s + 1);
                if (e > s) Wrap(s, e);
            }
        if (none)
            foreach (Match c in NullLeft.Matches(m)) edits.Add((c.Index, c.Length, 0, new string(c.Value.Select(ch => ch == '\n' ? '\n' : ' ').ToArray())));
        if (edits.Count == 0) return apex;
        var sb = new StringBuilder(apex.Length + 16);
        var at = 0;
        foreach (var x in edits.OrderBy(x => x.At).ThenBy(x => x.Order))
        {
            if (x.At < at) return apex;
            sb.Append(apex, at, x.At - at).Append(x.Text);
            at = x.At + x.Len;
        }
        return sb.Append(apex, at, apex.Length - at).ToString();
    }

    private static readonly Regex Inner = new(@"^\(\s*(?:(?:global::)?Apex\.System\.)?(?:string|object|ID|Date|Datetime|Time|Blob|int|long|decimal|double|bool|Apex(?:Integer|Long|Decimal|Double|Boolean))\s*\)$", RegexOptions.Compiled);

    // Start of the operand when a parenthesized group is itself a cast.
    internal static int InnerCast(string s, int open, int end)
    {
        if (end - open > 60 || !Inner.IsMatch(s.Substring(open, end - open))) return -1;
        var n = SourceScanner.NextNonSpace(s, end);
        return n < s.Length && (SourceScanner.IsIdent(s[n]) || s[n] is '(' or '@' or '\u0001') ? n : -1;
    }

    internal static int LiteralEnd(string s, int i)
    {
        while (i < s.Length && s[i] == '\u0001') i++;
        return i;
    }

    private static bool Keyword(string m, int at)
    {
        var b = SourceScanner.PrevNonSpace(m, at - 1);
        if (b < 0 || !SourceScanner.IsIdent(m[b])) return false;
        var s = b;
        while (s > 0 && SourceScanner.IsIdent(m[s - 1])) s--;
        return m.Substring(s, b - s + 1).ToLowerInvariant() is "if" or "while" or "for" or "switch" or "catch";
    }

    private static int Operand(string m, int i)
    {
        i = SourceScanner.NextNonSpace(m, i);
        if (i >= m.Length) return -1;
        if (m[i] is '-' or '+' or '~' or '!') return Operand(m, i + 1);
        if (One.Match(m, i) is { Success: true } c && i + c.Length < m.Length && (SourceScanner.IsIdent(m[i + c.Length]) || m[i + c.Length] is '(' or '\u0001' or '-' or '+' or '~' or '!'))
            return Operand(m, i + c.Length);
        var made = false;
        if (m[i] == '(') { i = SourceScanner.FindClose(m, i) + 1; if (i <= 0) return -1; }
        else if (m[i] == '\u0001') { while (i < m.Length && m[i] == '\u0001') i++; }
        else if (char.IsDigit(m[i]))
        {
            while (i < m.Length && (SourceScanner.IsIdent(m[i]) || m[i] == '.' && i + 1 < m.Length && char.IsDigit(m[i + 1]))) i++;
            return i;
        }
        else if (SourceScanner.IsIdent(m[i]))
        {
            var s = i;
            while (i < m.Length && SourceScanner.IsIdent(m[i])) i++;
            if (string.Equals(m.Substring(s, i - s), "new", StringComparison.OrdinalIgnoreCase))
            {
                made = true;
                while (i < m.Length && (SourceScanner.IsIdent(m[i]) || m[i] is '.' or '<' or '>' or ',' or ' ')) i++;
            }
        }
        else return -1;
        while (i < m.Length)
        {
            var ch = m[i];
            if (ch is '(' or '[' || ch == '{' && made) { i = SourceScanner.FindClose(m, i) + 1; if (i <= 0) return -1; continue; }
            var dot = ch == '.' ? i : ch == '?' && i + 1 < m.Length && m[i + 1] == '.' ? i + 1 : -1;
            if (dot < 0 || dot + 1 >= m.Length || !SourceScanner.IsIdent(m[dot + 1])) break;
            i = dot + 1;
            while (i < m.Length && SourceScanner.IsIdent(m[i])) i++;
        }
        return i;
    }

    // ---------- repairs ----------

    internal static bool Repair(string id, string[] q, SyntaxNode node, SemanticModel model, Dictionary<TextSpan, string> wraps)
    {
        switch (id)
        {
            case "CS0030" when q.Length == 2 && q[0] == "Apex.System.Datetime" && q[1] == "Apex.System.Date":
                if (node.FirstAncestorOrSelf<CastExpressionSyntax>() is { } cast) wraps.TryAdd(cast.Expression.Span, "((object)");
                return true;
            case "CS0020":
                if (node.FirstAncestorOrSelf<BinaryExpressionSyntax>() is { } div && div.IsKind(SyntaxKind.DivideExpression))
                {
                    var kind = model.GetTypeInfo(div).Type?.SpecialType ?? model.GetTypeInfo(div.Left).Type?.SpecialType;
                    var fn = kind switch { SpecialType.System_Int64 => "ToLong", SpecialType.System_Decimal => "ToDecimal", SpecialType.System_Int32 => "ToInteger", _ => null };
                    if (fn != null) wraps.TryAdd(div.Left.Span, Sys + "ApexBoxing." + fn + "(");
                }
                return true;
            case "CS0029" or "CS0266" or "CS1503" when q.Length == 2 && q[0] == "Apex.System.List<Apex.System.Date>" && q[1] == "Apex.System.List<Apex.System.Datetime>":
            {
                var e = node switch { ArgumentSyntax a => a.Expression, EqualsValueClauseSyntax v => v.Value, ReturnStatementSyntax r => r.Expression, ExpressionSyntax x => x, _ => node.FirstAncestorOrSelf<ExpressionSyntax>() };
                if (id == "CS1503" && e?.AncestorsAndSelf().OfType<ArgumentSyntax>().FirstOrDefault() is { } arg) e = arg.Expression;
                if (e is AssignmentExpressionSyntax assign) e = assign.Right;
                if (e != null) wraps.TryAdd(e.Span, Sys + "ApexCovariance.Up<" + Sys + "List<" + Sys + "Datetime>>(");
                return true;
            }
            case "CS1503" or "CS0172" or "CS0173" or "CS9342":
            {
                var c = node.FirstAncestorOrSelf<ConditionalExpressionSyntax>() ?? (node is ArgumentSyntax ? node.DescendantNodes().OfType<ConditionalExpressionSyntax>().FirstOrDefault() : null);
                if (c == null) return false;
                var l = model.GetTypeInfo(c.WhenTrue).Type;
                var r = model.GetTypeInfo(c.WhenFalse).Type;
                if (l?.SpecialType == SpecialType.System_String && Is(r, "ID")) wraps.TryAdd(c.WhenFalse.Span, "((string)");
                else if (r?.SpecialType == SpecialType.System_String && Is(l, "ID")) wraps.TryAdd(c.WhenFalse.Span, "((" + Sys + "ID)");
                else return false;
                return true;
            }
        }
        return false;
    }

    // ---------- semantic rewrites ----------

    private sealed class Edits
    {
        public readonly List<(int At, int Len, int Order, string Text)> Spans = new();
        public void Put(TextSpan s, string text) => Spans.Add((s.Start, s.Length, 0, text));
        public void Wrap(SyntaxNode n, string open, string close = ")")
        {
            Spans.Add((n.SpanStart, 0, 1_000_000_000 - n.Span.Length, open));
            Spans.Add((n.Span.End, 0, -1_000_000_000 + n.Span.Length, close));
        }
    }

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            SemanticModel model = null;
            var e = new Edits();
            try { Visit(tree, () => model ??= compilation.GetSemanticModel(tree), e); }
            catch (global::System.Exception) { return; }
            if (e.Spans.Count == 0) return;
            var changes = e.Spans.GroupBy(x => x.At).OrderBy(g => g.Key)
                .Select(g => new TextChange(new TextSpan(g.Key, g.Max(x => x.Len)), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))));
            edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    private static bool Is(ITypeSymbol t, string name) =>
        t is INamedTypeSymbol n && n.Name == name && n.ContainingNamespace?.ToDisplayString() == "Apex.System";

    private static ITypeSymbol NullableOf(ITypeSymbol t) =>
        t is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n ? n.TypeArguments[0] : null;

    private static int Rank(ITypeSymbol t)
    {
        if (t == null) return 0;
        t = NullableOf(t) ?? t;
        return t.SpecialType switch
        {
            SpecialType.System_Int32 => 1, SpecialType.System_Int64 => 2, SpecialType.System_Double => 3, SpecialType.System_Decimal => 4,
            _ => !Is(t, t.Name) ? 0 : t.Name switch { "ApexInteger" => 1, "ApexLong" => 2, "ApexDouble" => 3, "ApexDecimal" => 4, _ => 0 }
        };
    }

    private static ExpressionSyntax Bare(ExpressionSyntax x)
    {
        while (x is ParenthesizedExpressionSyntax p) x = p.Expression;
        return x;
    }

    private static bool Null(ExpressionSyntax x) => Bare(x).IsKind(SyntaxKind.NullLiteralExpression);
    private static bool Obj(ITypeSymbol t) => t?.SpecialType == SpecialType.System_Object;

    private static void Visit(SyntaxTree tree, Func<SemanticModel> model, Edits e)
    {
        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            switch (node)
            {
                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access } call:
                    Call(call, access, model, e);
                    break;
                case ObjectCreationExpressionSyntax { Type: GenericNameSyntax { Identifier.ValueText: "List" }, ArgumentList.Arguments.Count: 1 } made:
                {
                    var src = made.ArgumentList.Arguments[0].Expression;
                    if (src is ObjectCreationExpressionSyntax || model().GetTypeInfo(src).Type is not INamedTypeSymbol { TypeArguments.Length: 1 } lt || !Is(lt, "List")) break;
                    var el2 = lt.TypeArguments[0];
                    var rec = false;
                    for (var up = el2.BaseType; up != null; up = up.BaseType) if (Is(up, "SObject")) rec = true;
                    if ((rec || Is(el2, "ID")) && SymbolEqualityComparer.Default.Equals(model().GetTypeInfo(made).Type, lt)) e.Wrap(src, Rt + "Copied(");
                    break;
                }
                case CastExpressionSyntax cast:
                    Cast(cast, model, e);
                    break;
                case BinaryExpressionSyntax b:
                    Binary(b, model, e);
                    break;
                case PrefixUnaryExpressionSyntax u when u.Kind() is SyntaxKind.UnaryMinusExpression or SyntaxKind.UnaryPlusExpression or SyntaxKind.BitwiseNotExpression:
                    if (Bare(u.Operand) is ConditionalAccessExpressionSyntax or MemberAccessExpressionSyntax && Rank(NullableOf(model().GetTypeInfo(u.Operand).Type)) > 0 && Sourced(u.Operand, model()))
                        e.Wrap(u.Operand, Rt + "Need(");
                    break;
                case ElementAccessExpressionSyntax { ArgumentList.Arguments.Count: 1 } el:
                {
                    var index = el.ArgumentList.Arguments[0].Expression;
                    if (el.Parent is AssignmentExpressionSyntax a && a.Left == el && a.IsKind(SyntaxKind.SimpleAssignmentExpression))
                    {
                        if (Null(a.Right) || el.Expression is not IdentifierNameSyntax || !Narrows(model, el.Expression, a.Right)) break;
                        e.Spans.Add((a.SpanStart, 0, 1_000_000_000 - a.Span.Length, Rt + "Assign("));
                        e.Put(TextSpan.FromBounds(el.Expression.Span.End, index.SpanStart), ", ");
                        e.Put(TextSpan.FromBounds(index.Span.End, a.Right.SpanStart), ", ");
                        e.Spans.Add((a.Span.End, 0, -1_000_000_000 + a.Span.Length, ")"));
                        break;
                    }
                    if (index is LiteralExpressionSyntax) break;
                    if (!Is(model().GetTypeInfo(index).Type, "ApexInteger") || !Is(model().GetTypeInfo(el.Expression).Type, "List")) break;
                    e.Wrap(index, Rt + "Index(");
                    break;
                }
            }
        }
    }

    private static bool Sourced(ExpressionSyntax x, SemanticModel m)
    {
        x = Bare(x);
        if (x is ConditionalAccessExpressionSyntax) return true;
        if (x is not MemberAccessExpressionSyntax || m.GetSymbolInfo(x).Symbol is not IPropertySymbol { IsStatic: false } p) return false;
        for (var t = (ITypeSymbol)p.ContainingType; t != null; t = t.BaseType) if (Is(t, "SObject")) return true;
        return false;
    }

    private static void Binary(BinaryExpressionSyntax b, Func<SemanticModel> model, Edits e)
    {
        var kind = b.Kind();
        if (kind is not (SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression or
            SyntaxKind.BitwiseAndExpression or SyntaxKind.BitwiseOrExpression or SyntaxKind.ExclusiveOrExpression or SyntaxKind.LeftShiftExpression or SyntaxKind.RightShiftExpression)) return;
        if (kind == SyntaxKind.AddExpression && (Null(b.Left) || Null(b.Right)))
        {
            var (none, other) = Null(b.Right) ? (b.Right, b.Left) : (b.Left, b.Right);
            if (!Null(other) && model().GetTypeInfo(other).Type?.SpecialType == SpecialType.System_String) e.Put(Bare(none).Span, "\"null\"");
            return;
        }
        foreach (var side in new[] { b.Left, b.Right })
        {
            if (Bare(side) is not (ConditionalAccessExpressionSyntax or MemberAccessExpressionSyntax)) continue;
            if (Rank(NullableOf(model().GetTypeInfo(side).Type)) == 0 || Rank(NullableOf(model().GetTypeInfo(b).Type)) == 0) continue;
            if (Sourced(side, model())) e.Wrap(side, Rt + "Need(");
        }
    }

    private static void Cast(CastExpressionSyntax cast, Func<SemanticModel> model, Edits e)
    {
        var name = cast.Type.ToString();
        var dot = name.LastIndexOfAny(new[] { '.', ':' });
        if (dot >= 0) name = name[(dot + 1)..];
        var text = name == "ID" && Bare(cast.Expression).IsKind(SyntaxKind.StringLiteralExpression);
        if (!text && (Bare(cast.Expression) is not CastExpressionSyntax inner || inner.Type.ToString() != "object")) return;
        var fn = name switch
        {
            "ID" => Sys + "ApexInstanceOf.ToId(",
            "ApexInteger" => Rt + "CastInteger(", "ApexLong" => Rt + "CastLong(",
            "ApexDecimal" => Sys + "ApexBoxing.ToDecimal(", "ApexDouble" => Sys + "ApexBoxing.ToDouble(",
            _ => null
        };
        if (fn == null) return;
        e.Put(TextSpan.FromBounds(cast.SpanStart, cast.Expression.SpanStart), fn);
        e.Spans.Add((cast.Expression.Span.End, 0, -1_000_000_000 + cast.Span.Length, ")"));
    }

    private static void Call(InvocationExpressionSyntax call, MemberAccessExpressionSyntax access, Func<SemanticModel> model, Edits e)
    {
        var name = access.Name.Identifier.ValueText;
        var args = call.ArgumentList.Arguments;
        switch (name)
        {
            case "ToInteger" or "ToLong" or "ToInt" when args.Count == 1:
            {
                var owner = access.Expression.ToString();
                var fn = (owner, name) switch
                {
                    ("ApexBoxing", "ToInteger") => "CastInteger", ("ApexBoxing", "ToLong") => "CastLong",
                    ("ApexUnbox", "ToInt") => "UnboxInteger", ("ApexUnboxValue", "ToInt") => "CastInteger", _ => null
                };
                if (fn == null) return;
                var arg = Bare(args[0].Expression);
                var m = model();
                if (!Obj(m.GetTypeInfo(arg).Type)) return;
                var how = Origin(m, arg, 0);
                if (how == 0) return;
                if (how == 3) fn = "Math" + fn.Replace("Cast", "");
                e.Put(access.Span, Rt + fn);
                return;
            }
            case "Down" when args.Count == 1 && access.ToString().EndsWith("IterableOrigin.Down<global::Apex.System.ID>") && Bare(args[0].Expression) is CastExpressionSyntax { Type: var boxed } && boxed.ToString() == "object":
                e.Put(access.Span, Sys + "ApexInstanceOf.ToId");
                return;
            case "Cast" when args.Count == 1 && access.Name is GenericNameSyntax g && g.TypeArgumentList.Arguments.Count == 1:
            {
                var target = g.TypeArgumentList.Arguments[0].ToString().Replace(Sys, "");
                if (target != "List<ID>" || !access.Expression.ToString().EndsWith("ApexCovariance")) return;
                if (Obj(model().GetTypeInfo(args[0].Expression).Type)) e.Put(access.Span, Rt + "CastIds");
                return;
            }
            case "Eq" or "Neq" when args.Count == 2 && access.Expression.ToString().EndsWith("ApexStdlib"):
            {
                var (l, r) = (args[0].Expression, args[1].Expression);
                if (Null(l) || Null(r) || l.IsKind(SyntaxKind.NumericLiteralExpression) || r.IsKind(SyntaxKind.NumericLiteralExpression)) return;
                var m = model();
                var lt = m.GetTypeInfo(l).Type;
                var rt = m.GetTypeInfo(r).Type;
                if (Is(lt, "ID") && rt?.SpecialType == SpecialType.System_String || Is(rt, "ID") && lt?.SpecialType == SpecialType.System_String)
                    e.Put(access.Span, Rt + "Id" + name);
                return;
            }
            case "add" or "set" when args.Count is 1 or 2:
            {
                if (name == "add" && args.Count == 2 && args[0].Expression is not LiteralExpressionSyntax && Is(model().GetTypeInfo(args[0].Expression).Type, "ApexInteger") &&
                    model().GetSymbolInfo(call).Symbol is IMethodSymbol { ContainingType: var o } && Is(o, "List"))
                    e.Wrap(args[0].Expression, Rt + "InsertIndex(");
                var item = args[^1].Expression;
                if (Null(item) || name == "set" && args.Count != 2 || !Narrows(model, access.Expression, item)) return;
                if (model().GetSymbolInfo(call).Symbol is not IMethodSymbol { IsExtensionMethod: false, ContainingType: var list } || !Is(list, "List")) return;
                var fn = name == "set" ? "Set(" : args.Count == 2 ? "Insert(" : "Add(";
                e.Spans.Add((access.Expression.SpanStart, 0, 1_000_000_000 - call.Span.Length, Rt + fn));
                e.Put(TextSpan.FromBounds(access.Expression.Span.End, args[0].SpanStart), ", ");
                return;
            }
        }
    }

    private static bool Narrows(Func<SemanticModel> model, ExpressionSyntax list, ExpressionSyntax item)
    {
        var rank = Rank(model().GetTypeInfo(item).Type);
        if (rank is not (1 or 2)) return false;
        return model().GetTypeInfo(list).Type is INamedTypeSymbol { TypeArguments.Length: 1 } t && Is(t, "List") &&
            !t.TypeArguments[0].IsValueType && Rank(t.TypeArguments[0]) > rank;
    }

    private static bool MathCall(ExpressionSyntax x) => Bare(x) is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax a } &&
        (a.Expression.ToString().EndsWith("ApexMath") || a.Expression.ToString() == "Math");

    // 1: the value's Apex type is known. 2: it comes from user code or an untyped JSON tree. 0: unknown.
    private static int Origin(SemanticModel m, ExpressionSyntax x, int depth)
    {
        if (depth > 3) return 0;
        x = Bare(x);
        switch (x)
        {
            case CastExpressionSyntax c when c.Type.ToString() == "object":
                return Known(m, c.Expression) ? 1 : Origin(m, c.Expression, depth + 1);
            case ElementAccessExpressionSyntax el:
                return Is(m.GetTypeInfo(el.Expression).Type, "List") ? 2 : 0;
            case InvocationExpressionSyntax call:
            {
                if (m.GetSymbolInfo(call).Symbol is not IMethodSymbol s) return 0;
                if (Is(s.ContainingType, "JSON") && s.Name == "UserDeserializeUntyped") return 1;
                if (Is(s.ContainingType, "ApexBoxing") && s.Name == "Box" && call.ArgumentList.Arguments.Count == 1)
                    return Known(m, call.ArgumentList.Arguments[0].Expression) ? 1 : 0;
                if ((Is(s.ContainingType, "Map") || Is(s.ContainingType, "List")) && s.Name == "get") return 2;
                return s.Locations.Any(l => l.IsInSource) && Obj(s.ReturnType) ? 2 : 0;
            }
            case IdentifierNameSyntax or MemberAccessExpressionSyntax:
                switch (m.GetSymbolInfo(x).Symbol)
                {
                    case ILocalSymbol local: return Local(m, local, depth + 1);
                    case IParameterSymbol p when p.Locations.Any(l => l.IsInSource): return 2;
                    case IFieldSymbol f when f.Locations.Any(l => l.IsInSource): return 2;
                    case IPropertySymbol p when p.Locations.Any(l => l.IsInSource): return 2;
                }
                return 0;
        }
        return 0;
    }

    private static int Local(SemanticModel m, ILocalSymbol local, int depth)
    {
        var decl = local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
        if (decl is ForEachStatementSyntax each) return Is(m.GetTypeInfo(each.Expression).Type, "List") || Is(m.GetTypeInfo(each.Expression).Type, "Set") ? 2 : 0;
        if (decl is not VariableDeclaratorSyntax v) return 0;
        var scope = v.Ancestors().OfType<MemberDeclarationSyntax>().FirstOrDefault();
        if (scope == null) return 0;
        var values = new List<ExpressionSyntax>();
        if (v.Initializer?.Value is { } init && !init.IsKind(SyntaxKind.DefaultLiteralExpression) && !Null(init)) values.Add(init);
        foreach (var a in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
            if (a.Left is IdentifierNameSyntax i && i.Identifier.ValueText == local.Name && !Null(a.Right)) values.Add(a.Right);
        var how = 0;
        foreach (var value in values)
        {
            var one = Known(m, value) ? MathCall(value) ? 3 : 1 : Origin(m, value, depth);
            if (one == 0) return 0;
            how = how == 0 || how == one ? one : 2;
        }
        return how;
    }

    private static bool Known(SemanticModel m, ExpressionSyntax x)
    {
        x = Bare(x);
        switch (x)
        {
            case LiteralExpressionSyntax l: return l.IsKind(SyntaxKind.NumericLiteralExpression);
            case PrefixUnaryExpressionSyntax u: return Known(m, u.Operand);
            case CastExpressionSyntax c: return Rank(m.GetTypeInfo(c).Type) > 0;
            case BinaryExpressionSyntax b: return Known(m, b.Left) && Known(m, b.Right);
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax a } call:
            {
                var owner = a.Expression.ToString();
                var name = a.Name.Identifier.ValueText;
                if (owner.EndsWith("ApexBoxing") && call.ArgumentList.Arguments.Count == 1)
                    return name == "Box" ? Known(m, call.ArgumentList.Arguments[0].Expression) : Rank(m.GetTypeInfo(call).Type) > 0 && Known(m, call.ArgumentList.Arguments[0].Expression);
                if (owner.EndsWith("ApexParse")) return name is "Integer" or "Long" or "Decimal" or "Double" or "IntegerOrNull" or "LongOrNull" or "DecimalOrNull" or "DoubleOrNull";
                if (owner.EndsWith("ApexMath") || owner == "Math") return name is "sqrt" or "pow" or "exp" or "log" or "log10" or "cbrt" or "random" or "floor" or "ceil" or "rint";
                return false;
            }
            case IdentifierNameSyntax:
                return m.GetSymbolInfo(x).Symbol is ILocalSymbol or IParameterSymbol && Rank(m.GetTypeInfo(x).Type) > 0;
        }
        return false;
    }
}
