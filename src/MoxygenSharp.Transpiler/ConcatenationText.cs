using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// C# concatenates null as "" and booleans as "True"/"False", where Apex writes "null",
// "true" and "false". Operands whose C# text can differ are routed through ApexInstanceOf.Text.
public static class ConcatenationText
{
    private const string Prefix = "global::Apex.System.ApexInstanceOf.Text(";
    private static readonly HashSet<string> Wrappers = new() { "ApexInteger", "ApexLong", "ApexDouble", "ApexDecimal", "ApexBoolean" };

    // Passes run in this order. Add new ones on their own line.
    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        compilation = Wide5BCompat.Coalesce(compilation, isUser);
        compilation = NullableParse.Apply(compilation, isUser);
        compilation = OrgCCompat.Apply(compilation, isUser);
        compilation = Text(compilation, isUser);
        compilation = Wide6ECompat.BoundStrings(compilation, isUser);
        compilation = IterableCasts.Apply(compilation, isUser);
        compilation = Wide12BCompat.Apply(compilation, isUser);
        compilation = Wide8CCompat.UserPuts(compilation, isUser);
        compilation = Wide24BCompat.Apply(compilation, isUser);
        compilation = Wide10MCompat.Apply(compilation, isUser);
        compilation = Wide10ACompat.Apply(compilation, isUser);
        compilation = Wide13AInit.Apply(compilation, isUser);
        compilation = Wide15AInit.Apply(compilation, isUser);
        compilation = Wide11ACompat.Apply(compilation, isUser);
        compilation = Wide16ACompat.Apply(compilation, isUser);
        compilation = Wide19CCompat.Apply(compilation, isUser);
        compilation = Wide21CCompat.Apply(compilation, isUser);
        compilation = Wide22CCompat.Apply(compilation, isUser);
        compilation = Wide23CCompat.Apply(compilation, isUser);
        compilation = Wide15ADecimals.Apply(compilation, isUser);
        compilation = Wide24MBinds.Apply(compilation, isUser);
        return compilation;
    }

    private static CSharpCompilation Text(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var edits = new ConcurrentBag<(SyntaxTree Old, SyntaxTree New)>();
        Parallel.ForEach(compilation.SyntaxTrees.Where(isUser), tree =>
        {
            var text = tree.GetText();
            if (text.ToString().IndexOf('+') < 0) return;
            var root = tree.GetRoot();
            SemanticModel model = null;
            var spans = new List<TextSpan>();
            foreach (var node in root.DescendantNodes())
            {
                if (node is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression))
                {
                    if (Plain(b.Left) && Plain(b.Right) && !Tiny(b.Left) && !Tiny(b.Right)) continue;
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetTypeInfo(b).Type?.SpecialType != SpecialType.System_String) continue;
                    if (model.GetConstantValue(b) is { HasValue: true } k && !(k.Value is string folded && folded.Contains("0.000000")) && !NullChoice(model, b.Left) && !NullChoice(model, b.Right)) continue;
                    if (b.Ancestors().Any(a => a is AttributeSyntax || a is FieldDeclarationSyntax f && f.Modifiers.Any(SyntaxKind.ConstKeyword) || a is LocalDeclarationStatementSyntax { IsConst: true })) continue;
                    Consider(model, b.Left, spans);
                    Consider(model, b.Right, spans);
                }
                else if (node is AssignmentExpressionSyntax s && s.IsKind(SyntaxKind.AddAssignmentExpression) && !Plain(s.Right))
                {
                    model ??= compilation.GetSemanticModel(tree);
                    if (model.GetTypeInfo(s.Left).Type?.SpecialType == SpecialType.System_String) Consider(model, s.Right, spans);
                }
            }
            if (spans.Count == 0) return;
            var changes = spans.SelectMany(s => new[] { (At: s.Start, Order: 1_000_000_000 - s.Length, Text: Prefix), (At: s.End, Order: -1_000_000_000 + s.Length, Text: ")") })
                .GroupBy(e => e.At).OrderBy(g => g.Key)
                .Select(g => new TextChange(new TextSpan(g.Key, 0), string.Concat(g.OrderBy(x => x.Order).Select(x => x.Text))));
            edits.Add((tree, tree.WithChangedText(text.WithChanges(changes))));
        });
        foreach (var (o, n) in edits) compilation = compilation.ReplaceSyntaxTree(o, n);
        return compilation;
    }

    public static void ApplyToFiles(IEnumerable<string> files, IEnumerable<MetadataReference> references, IEnumerable<string> userFiles)
    {
        var user = new HashSet<string>(userFiles.Select(Path.GetFullPath));
        var options = new CSharpParseOptions(LanguageVersion.CSharp13);
        var trees = files.Select(Path.GetFullPath).Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), options, f))
            .Where(t => !t.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)).ToList();
        var compilation = CSharpCompilation.Create("UserApex", trees, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, warningLevel: 0, concurrentBuild: true));
        var before = new HashSet<SyntaxTree>(trees);
        foreach (var tree in Apply(compilation, t => user.Contains(t.FilePath)).SyntaxTrees)
            if (!before.Contains(tree)) File.WriteAllText(tree.FilePath, tree.GetText().ToString());
    }

    private static bool NullChoice(SemanticModel model, ExpressionSyntax e) => e is ParenthesizedExpressionSyntax or ConditionalExpressionSyntax && model.GetConstantValue(e) is { HasValue: true, Value: null };

    private static bool Tiny(ExpressionSyntax e) => e is LiteralExpressionSyntax { Token.Value: decimal tiny } && tiny != 0 && tiny < 0.000001m;

    private static bool Plain(ExpressionSyntax e) => e is LiteralExpressionSyntax l && !l.IsKind(SyntaxKind.TrueLiteralExpression) && !l.IsKind(SyntaxKind.FalseLiteralExpression) && !l.IsKind(SyntaxKind.NullLiteralExpression)
        || e is BinaryExpressionSyntax b && b.IsKind(SyntaxKind.AddExpression);

    private static void Consider(SemanticModel model, ExpressionSyntax e, List<TextSpan> spans)
    {
        if (Tiny(e)) { spans.Add(e.Span); return; }
        if (Plain(e) || e is InterpolatedStringExpressionSyntax) return;
        if (e is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access })
        {
            var owner = access.Expression.ToString();
            if (owner.EndsWith("ApexInstanceOf") && access.Name.Identifier.ValueText == "Text") return;
        }
        if (e.IsKind(SyntaxKind.NullLiteralExpression)) { spans.Add(e.Span); return; }
        var type = model.GetTypeInfo(e).Type;
        if (type == null || type.TypeKind is TypeKind.Error or TypeKind.Dynamic or TypeKind.Pointer or TypeKind.TypeParameter) return;
        if (type.IsRefLikeType || type.IsStatic) return;
        if (model.GetConstantValue(e).HasValue && type.SpecialType != SpecialType.System_Boolean && !NullChoice(model, e)) return;
        var name = type.ToDisplayString();
        if (name.StartsWith("Apex.System.") && Wrappers.Contains(type.Name)) return;
        switch (type.SpecialType)
        {
            case SpecialType.System_Int32 or SpecialType.System_Int64 or SpecialType.System_Int16 or SpecialType.System_Byte or SpecialType.System_Char or SpecialType.System_Void:
                return;
        }
        if (type.TypeKind == TypeKind.Enum) return;
        if (type is INamedTypeSymbol { DelegateInvokeMethod: not null }) return;
        spans.Add(e.Span);
    }
}
