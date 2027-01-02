using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

internal static partial class LanguageCompatSupport
{
    private static readonly Regex StaticBlock = new(@"\bstatic\s*\{", RegexOptions.IgnoreCase);

    private static bool IsStaticBlock(Member b) => b.Body >= 0 && b.Header.Trim().Equals("static", StringComparison.OrdinalIgnoreCase);

    private static bool IsCtor(TypeDecl type, Member c) => c.IsMethod && c.Body >= 0 && string.IsNullOrEmpty(c.Type) && string.Equals(c.Name, type.Name, StringComparison.OrdinalIgnoreCase);

    // Records which static fields follow each static block, since generated code gathers the blocks in one constructor.
    private static string MarkStaticInit(string apex)
    {
        if (!StaticBlock.IsMatch(apex)) return apex;
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (var type in Scan(m, true).Where(t => t.Kind == "class"))
        {
            var blocks = type.Members.Where(IsStaticBlock).ToList();
            if (blocks.Count == 0) continue;
            var fields = type.Members.Where(f => !f.IsMethod && f.Body < 0 && f.Name != null && f.Has("static") && f.Header.Contains('=') && f.Start > blocks[0].Start).ToList();
            if (fields.Count == 0) continue;
            for (var k = 0; k < blocks.Count; k++)
            {
                var from = blocks[k].Start;
                var to = k + 1 < blocks.Count ? blocks[k + 1].Start : int.MaxValue;
                var names = fields.Where(f => f.Start > from && f.Start < to)
                    .SelectMany(f => SourceScanner.SplitArgs(f.Header, false).Select((p, i) => i == 0 ? f.Name : Regex.Match(p, @"^\s*(\w+)").Groups[1].Value))
                    .Where(n => n.Length > 0);
                edits.Add((blocks[k].Body + 1, 0, " Wide11ACompat.InitBegin();"));
                edits.Add((blocks[k].BodyEnd, 0, $" Wide11ACompat.InitEnd('{string.Join(",", names)}');"));
            }
        }
        return Apply(apex, edits);
    }

    private static string ImplicitCtorMark(TypeDecl type) =>
        Regex.IsMatch(type.Header, @"\bextends\b", RegexOptions.IgnoreCase) ? " Wide11ACompat.InitBegin();" : "";
}

internal static class Wide11ACompat
{
    private const string Rt = "global::Apex.System.Wide11ACompat.";

    public static string Compared(string name, string call) => name switch
    {
        "compareTo" => Rt + "Compared(" + call + ")",
        "compare" => Rt + "Ordered(" + call + ")",
        _ => call
    };

    private static bool Is(ITypeSymbol t, string name) =>
        t is INamedTypeSymbol n && n.Name == name && n.ContainingNamespace?.ToDisplayString() == "Apex.System";

    private static bool IsLevel(ITypeSymbol t)
    {
        if (t is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n) t = n.TypeArguments[0];
        return t is { TypeKind: TypeKind.Enum, Name: "AccessLevel" } && t.ContainingType?.Name == "System" && Is(t.ContainingType, "System");
    }

    private static bool IsRecord(ITypeSymbol t)
    {
        if (t is not { TypeKind: TypeKind.Class }) return false;
        if (Is(t, "AggregateResult")) return true;
        for (; t != null; t = t.BaseType) if (Is(t, "SObject")) return true;
        return false;
    }

    private sealed class Edits
    {
        public readonly List<(int At, int Len, int Order, string Text)> Spans = new();
        public void Put(int at, int len, string text) => Spans.Add((at, len, 0, text));
        public void Wrap(SyntaxNode outer, SyntaxNode inner, string fn)
        {
            var len = outer.Span.Length;
            Spans.Add((outer.SpanStart, inner.SpanStart - outer.SpanStart, 1_000_000_000 - len, fn + "("));
            Spans.Add((inner.Span.End, outer.Span.End - inner.Span.End, -1_000_000_000 + len, ")"));
        }
        public SyntaxTree Apply(SyntaxTree tree) => tree.WithChangedText(tree.GetText().WithChanges(Spans.GroupBy(e => e.At).OrderBy(g => g.Key)
            .Select(g => new TextChange(new TextSpan(g.Key, g.Max(x => x.Len)), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))))));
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

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser) =>
        Pass(Pass(compilation, isUser, Calls), isUser, Initializers);

    private static void Calls(SyntaxTree tree, Func<SemanticModel> model, Edits e)
    {
        var source = tree.GetText().ToString();
        var levels = source.Contains("AccessLevel");
        if (!levels && !source.Contains("keySet") && !source.Contains(" is ") && !source.Contains("compareTo(object other)")) return;
        foreach (var node in tree.GetRoot().DescendantNodes())
        {
            switch (node)
            {
                case InvocationExpressionSyntax { ArgumentList.Arguments.Count: 0 } call:
                {
                    var name = call.Expression switch
                    {
                        MemberAccessExpressionSyntax a => a.Name,
                        MemberBindingExpressionSyntax b => b.Name,
                        _ => null
                    };
                    if (name?.Identifier.ValueText == "keySet" && model().GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: false } k && Is(k.ContainingType, "Map"))
                        e.Put(name.SpanStart, name.Span.Length, "LiveKeys");
                    else if (levels && name?.Identifier.ValueText == "toString" && call.Expression is MemberAccessExpressionSyntax acc && IsLevel(model().GetTypeInfo(acc.Expression).Type))
                        e.Wrap(call, acc.Expression, Rt + "toString");
                    break;
                }
                case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.IsExpression):
                {
                    if (b.Right is GenericNameSyntax || b.Left is LiteralExpressionSyntax) break;
                    var target = model().GetTypeInfo(b.Right).Type;
                    if (!IsRecord(target)) break;
                    if (model().GetTypeInfo(b.Left).Type?.SpecialType != SpecialType.System_Object) break;
                    e.Wrap(b, b.Left, Rt + "Is<" + target.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ">");
                    break;
                }
                case BinaryExpressionSyntax b when levels && b.IsKind(SyntaxKind.AddExpression):
                    foreach (var side in new[] { b.Left, b.Right })
                        if (side is not (LiteralExpressionSyntax or BinaryExpressionSyntax) && IsLevel(model().GetTypeInfo(side).Type) && model().GetTypeInfo(b).Type?.SpecialType == SpecialType.System_String)
                            e.Wrap(side, side, "global::Apex.System.ApexInstanceOf.Text");
                    break;
                case AssignmentExpressionSyntax s when levels && s.IsKind(SyntaxKind.AddAssignmentExpression):
                    if (IsLevel(model().GetTypeInfo(s.Right).Type) && model().GetTypeInfo(s.Left).Type?.SpecialType == SpecialType.System_String)
                        e.Wrap(s.Right, s.Right, "global::Apex.System.ApexInstanceOf.Text");
                    break;
                case ClassDeclarationSyntax cls:
                    DropDuplicateBridge(cls, e);
                    break;
            }
        }
    }

    private static void DropDuplicateBridge(ClassDeclarationSyntax cls, Edits e)
    {
        var bridges = cls.Members.OfType<MethodDeclarationSyntax>()
            .Where(m => m.ExplicitInterfaceSpecifier != null && m.Identifier.ValueText == "compareTo" && m.ExplicitInterfaceSpecifier.Name.ToString().EndsWith("Comparable")).ToList();
        if (bridges.Count < 2) return;
        foreach (var extra in bridges.Where(m => m.ReturnType.ToString() != "int")) e.Put(extra.SpanStart, extra.Span.Length, "");
    }

    // ---------- initialization order ----------

    private static InvocationExpressionSyntax Marker(StatementSyntax s, string name) =>
        s is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax a } call } &&
        a.Name.Identifier.ValueText == name && a.Expression.ToString().EndsWith("Wide11ACompat") ? call : null;

    private static bool Blank(ExpressionSyntax v) => v == null || v.IsKind(SyntaxKind.NullLiteralExpression) || v.IsKind(SyntaxKind.DefaultLiteralExpression) || v is DefaultExpressionSyntax;

    private static bool Constant(ExpressionSyntax v, Func<SemanticModel> model) =>
        v is LiteralExpressionSyntax || model().GetConstantValue(v).HasValue;

    private sealed class Init { public int At; public string Text; }

    private static void Initializers(SyntaxTree tree, Func<SemanticModel> model, Edits e)
    {
        var source = tree.GetText().ToString();
        var marked = source.Contains("Wide11ACompat.Init");
        if (!marked && !source.Contains("moxygenInstanceInit") && !Regex.IsMatch(source, @"\bclass\s+@?\w+\s*:")) return;
        foreach (var cls in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
        {
            if (marked) StaticOrder(cls, model, e);
            InstanceOrder(cls, model, e);
        }
    }

    // Moves the initializer of one declarator out of its declaration and returns the assignment.
    private static string Take(FieldDeclarationSyntax f, VariableDeclaratorSyntax v, string owner, Edits e)
    {
        var value = v.Initializer.Value;
        var text = value is InitializerExpressionSyntax ? $"new {f.Declaration.Type}{value}" : value.ToString();
        var from = v.Identifier.Span.End;
        e.Put(from, v.Initializer.Span.End - from, "");
        return $"{owner}.{v.Identifier.Text} = {text};";
    }

    private static void StaticOrder(ClassDeclarationSyntax cls, Func<SemanticModel> model, Edits e)
    {
        var ctor = cls.Members.OfType<ConstructorDeclarationSyntax>().FirstOrDefault(c => c.Modifiers.Any(SyntaxKind.StaticKeyword) && c.Body != null);
        if (ctor == null) return;
        var fields = new Dictionary<string, (FieldDeclarationSyntax F, VariableDeclaratorSyntax V)>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in cls.Members.OfType<FieldDeclarationSyntax>())
            if (f.Modifiers.Any(SyntaxKind.StaticKeyword) && !f.Modifiers.Any(SyntaxKind.ConstKeyword))
                foreach (var v in f.Declaration.Variables) fields[v.Identifier.ValueText] = (f, v);

        var late = new Dictionary<StatementSyntax, string>();
        var moved = new HashSet<VariableDeclaratorSyntax>();
        var bodies = new List<(StatementSyntax Outer, IEnumerable<StatementSyntax> Inner)>();
        if (ctor.Body.Statements.All(s => s is BlockSyntax)) bodies.AddRange(ctor.Body.Statements.Select(s => (s, (IEnumerable<StatementSyntax>)((BlockSyntax)s).Statements)));
        else bodies.Add((null, ctor.Body.Statements));

        var any = false;
        foreach (var (outer, inner) in bodies)
        {
            var end = inner.LastOrDefault(s => Marker(s, "InitEnd") != null);
            if (end == null) continue;
            any = true;
            var names = (Marker(end, "InitEnd").ArgumentList.Arguments[0].Expression as LiteralExpressionSyntax)?.Token.ValueText ?? "";
            var sb = new StringBuilder();
            foreach (var n in names.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!fields.TryGetValue(n, out var hit) && !fields.TryGetValue(n + "_kw", out hit)) continue;
                var value = hit.V.Initializer?.Value;
                if (Blank(value) || moved.Contains(hit.V)) continue;
                // Literal constants are settled before any initializer runs.
                if (hit.F.Modifiers.Any(SyntaxKind.ReadOnlyKeyword) && Constant(value, model)) continue;
                moved.Add(hit.V);
                sb.Append(' ').Append(Take(hit.F, hit.V, cls.Identifier.Text, e));
            }
            late[outer ?? end] = sb.ToString();
        }
        if (!any) return;
        foreach (var (outer, inner) in bodies)
            foreach (var s in inner)
            {
                if (Marker(s, "InitBegin") != null) e.Put(s.SpanStart, s.Span.Length, "");
                else if (Marker(s, "InitEnd") != null) e.Put(s.SpanStart, s.Span.Length, outer == null ? late[s] : "");
            }
        foreach (var (outer, _) in bodies)
            if (outer != null && late.TryGetValue(outer, out var after) && after.Length > 0) e.Put(outer.Span.End, 0, after);
    }

    private static void InstanceOrder(ClassDeclarationSyntax cls, Func<SemanticModel> model, Edits e)
    {
        var ctors = cls.Members.OfType<ConstructorDeclarationSyntax>().Where(c => !c.Modifiers.Any(SyntaxKind.StaticKeyword)).ToList();
        var marked = ctors.Count == 1 && ctors[0].Body?.Statements.FirstOrDefault() is { } first && Marker(first, "InitBegin") != null;
        if (marked) { var s0 = ctors[0].Body.Statements[0]; e.Put(s0.SpanStart, s0.Span.Length, ""); }
        var blocks = cls.Members.OfType<MethodDeclarationSyntax>().Where(m => m.Identifier.ValueText.StartsWith("moxygenInstanceInit")).ToList();
        var implicitCtor = marked || ctors.Count == 0;
        if (!implicitCtor && blocks.Count == 0) return;

        var derived = false;
        if (implicitCtor && cls.BaseList != null && !cls.Modifiers.Any(SyntaxKind.PartialKeyword) && model().GetDeclaredSymbol(cls) is INamedTypeSymbol sym && sym.BaseType is { } bt &&
            bt.Locations.Any(l => l.IsInSource) && !IsRecord(bt))
        {
            var root = bt;
            while (root.BaseType != null && root.BaseType.Locations.Any(l => l.IsInSource)) root = root.BaseType;
            derived = root.BaseType?.SpecialType == SpecialType.System_Object &&
                bt.InstanceConstructors.Any(c => c.Parameters.Length == 0 && c.DeclaredAccessibility != Accessibility.Private);
        }
        if (!derived && blocks.Count == 0) return;

        var fields = cls.Members.OfType<FieldDeclarationSyntax>().Where(f => !f.Modifiers.Any(SyntaxKind.StaticKeyword) && !f.Modifiers.Any(SyntaxKind.ConstKeyword)).ToList();
        var position = new Dictionary<string, int>();
        foreach (var f in fields) foreach (var v in f.Declaration.Variables) position[v.Identifier.ValueText] = v.SpanStart;
        foreach (var b in blocks) position[b.Identifier.ValueText] = b.SpanStart;

        var start = derived ? -1 : blocks[0].SpanStart;
        var take = fields.SelectMany(f => f.Declaration.Variables.Select(v => (F: f, V: v)))
            .Where(x => x.V.SpanStart > start && !Blank(x.V.Initializer?.Value)).ToList();

        var targets = ctors.Where(c => c.Body != null && !(c.Initializer?.IsKind(SyntaxKind.ThisConstructorInitializer) ?? false)).ToList();
        if (ctors.Count > 0 && targets.Count == 0) return;

        // Leading statements of each constructor that came from initializers.
        List<(StatementSyntax S, int At)> Leading(ConstructorDeclarationSyntax c)
        {
            var found = new List<(StatementSyntax, int)>();
            foreach (var s in c.Body.Statements)
            {
                if (Marker(s, "InitBegin") != null) continue;
                var name = (s as ExpressionStatementSyntax)?.Expression switch
                {
                    AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } a } => a.Name.Identifier.ValueText,
                    InvocationExpressionSyntax { Expression: IdentifierNameSyntax i } when i.Identifier.ValueText.StartsWith("moxygenInstanceInit") => i.Identifier.ValueText,
                    _ => null
                };
                if (name == null || !position.TryGetValue(name, out var at)) break;
                found.Add((s, at));
            }
            return found;
        }

        var plans = targets.Select(c => (C: c, L: Leading(c))).ToList();
        if (blocks.Count > 0 && plans.Any(p => p.L.Count(x => x.S is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax }) != blocks.Count)) return;
        var disordered = plans.Any(p => !p.L.Select(x => x.At).SequenceEqual(p.L.Select(x => x.At).OrderBy(x => x)));
        if (take.Count == 0 && !disordered) return;
        if (cls.Modifiers.Any(SyntaxKind.PartialKeyword)) return;

        var taken = take.Select(x => new Init { At = x.V.SpanStart, Text = Take(x.F, x.V, "this", e) }).ToList();
        if (ctors.Count == 0)
        {
            var access = cls.Modifiers.Any(SyntaxKind.AbstractKeyword) ? "protected" : "public";
            e.Put(cls.CloseBraceToken.SpanStart, 0, $" {access} {cls.Identifier.Text}() {{ {string.Join(" ", taken.Select(t => t.Text))} }} ");
            return;
        }
        foreach (var (c, lead) in plans)
        {
            var all = taken.Concat(lead.Select(x => new Init { At = x.At, Text = x.S.ToString() })).OrderBy(x => x.At);
            foreach (var (s, _) in lead) e.Put(s.SpanStart, s.Span.Length, "");
            e.Put(c.Body.OpenBraceToken.Span.End, 0, " " + string.Join(" ", all.Select(x => x.Text)) + " ");
        }
    }
}
