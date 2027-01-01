using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MoxygenSharp.Cli;

/// <summary>
/// Moves the static initialization of user classes into a method that runs once per test,
/// the first time the class is touched, as it would in a separate Apex transaction.
/// Returns null when the rewritten code does not compile.
/// </summary>
internal static class CheckRunLazyStatics
{
    private const string Ensure = "__moxygenStatics";
    private const string Guard = Ensure + "(); ";

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser, CSharpParseOptions options)
    {
        var result = compilation;
        var replaced = new List<SyntaxTree>();
        foreach (var tree in compilation.SyntaxTrees.Where(isUser))
        {
            var text = Rewrite(tree);
            if (text == null) continue;
            var next = CSharpSyntaxTree.ParseText(text, options, tree.FilePath);
            replaced.Add(next);
            result = result.ReplaceSyntaxTree(tree, next);
        }

        return replaced.Count > 0 && !result.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error) ? result : null;
    }

    private static bool IsStatic(MemberDeclarationSyntax m) => m.Modifiers.Any(SyntaxKind.StaticKeyword);

    internal static string Rewrite(SyntaxTree tree)
    {
        var source = tree.GetText().ToString();
        var edits = new List<(int At, int Len, string Text)>();
        foreach (var cls in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            RewriteClass(cls, edits);
        if (edits.Count == 0) return null;
        var sb = new StringBuilder(source);
        foreach (var (at, len, text) in edits.OrderByDescending(e => e.At).ThenByDescending(e => e.Len))
            sb.Remove(at, len).Insert(at, text);
        return sb.ToString();
    }

    private static void RewriteClass(ClassDeclarationSyntax cls, List<(int, int, string)> edits)
    {
        if (cls.TypeParameterList != null || cls.Modifiers.Any(SyntaxKind.PartialKeyword)) return;
        var fields = cls.Members.OfType<FieldDeclarationSyntax>().Where(IsStatic).ToList();
        var props = cls.Members.OfType<PropertyDeclarationSyntax>().Where(p => IsStatic(p) && p.AccessorList != null).ToList();
        var cctor = cls.Members.OfType<ConstructorDeclarationSyntax>().FirstOrDefault(IsStatic);
        if (fields.Count == 0 && props.Count == 0 && cctor == null) return;
        if (fields.Any(f => f.Declaration.Variables.Any(v => v.Initializer?.Value is InitializerExpressionSyntax))) return;

        var clear = new StringBuilder();
        var init = new StringBuilder();
        var n = 0;
        foreach (var f in fields)
        {
            var type = f.Declaration.Type.ToString();
            var mods = string.Join(" ", f.Modifiers.Where(m => !m.IsKind(SyntaxKind.ReadOnlyKeyword)).Select(m => m.Text));
            var attrs = string.Concat(f.AttributeLists.Select(a => a.ToString() + " "));
            var sb = new StringBuilder();
            foreach (var v in f.Declaration.Variables)
            {
                var store = "__moxygenStatic" + n++;
                sb.Append($"private static {type} {store}; {attrs}{mods} {type} {v.Identifier.Text} {{ get {{ {Guard}return {store}; }} set {{ {Guard}{store} = value; }} }} ");
                clear.Append($"{store} = default; ");
                if (v.Initializer != null) init.Append($"{store} = {v.Initializer.Value};\n");
            }
            edits.Add((f.SpanStart, f.Span.Length, sb.ToString()));
        }

        foreach (var p in props)
        {
            var accessors = p.AccessorList.Accessors;
            if (accessors.All(a => a.Body == null && a.ExpressionBody == null))
            {
                var store = "__moxygenStatic" + n++;
                var type = p.Type.ToString();
                var sb = new StringBuilder("{ ");
                foreach (var a in accessors)
                {
                    var mods = string.Concat(a.Modifiers.Select(m => m.Text + " "));
                    sb.Append(a.IsKind(SyntaxKind.GetAccessorDeclaration) ? $"{mods}get {{ {Guard}return {store}; }} " : $"{mods}set {{ {Guard}{store} = value; }} ");
                }
                sb.Append("} ");
                edits.Add((p.AccessorList.SpanStart, p.Span.End - p.AccessorList.SpanStart, sb.ToString()));
                edits.Add((p.SpanStart, 0, $"private static {type} {store}; "));
                clear.Append($"{store} = default; ");
                if (p.Initializer != null) init.Append($"{store} = {p.Initializer.Value};\n");
            }
            else foreach (var a in accessors) GuardBody(a.Body, edits);
        }

        foreach (var m in cls.Members)
        {
            if (m is MethodDeclarationSyntax method && IsStatic(method)) GuardBody(method.Body, edits);
            else if (m is ConstructorDeclarationSyntax ctor && !IsStatic(ctor)) GuardBody(ctor.Body, edits);
        }

        var body = "";
        if (cctor != null)
        {
            body = cctor.Body != null ? cctor.Body.ToString() : "{ " + cctor.ExpressionBody.Expression + "; }";
            edits.Add((cctor.SpanStart, cctor.Span.Length, ""));
        }

        const string gen = "global::Apex.System.StaticGeneration.Generation";
        var members = $"\nprivate static int __moxygenGeneration;\n" +
            $"private static void {Ensure}() {{ if (__moxygenGeneration == {gen}) return; __moxygenGeneration = {gen}; {clear}\n{init}__moxygenStaticInit(); }}\n" +
            $"private static void __moxygenStaticInit() {(body.Length > 0 ? body : "{ }")}\n";
        edits.Add((cls.CloseBraceToken.SpanStart, 0, members));
    }

    private static void GuardBody(BlockSyntax body, List<(int, int, string)> edits)
    {
        if (body != null) edits.Add((body.OpenBraceToken.Span.End, 0, " " + Guard));
    }
}
