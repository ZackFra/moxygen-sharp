using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MoxygenSharp.Cli;

/// <summary>
/// Each Apex test method starts with fresh static state. Adds a method to every class that
/// assigns its static fields again and reruns its static initializer.
/// </summary>
internal static class CheckRunStatics
{
    private const string Method = "__mxResetStatics";

    public static SyntaxTree Rewrite(SyntaxTree tree)
    {
        var root = new Rewriter().Visit(tree.GetRoot());
        return root == tree.GetRoot() ? tree : CSharpSyntaxTree.Create((CSharpSyntaxNode)root, (CSharpParseOptions)tree.Options, tree.FilePath, Encoding.UTF8);
    }

    public static Action<Assembly> Create()
    {
        (Type Type, MethodInfo Reset)[] targets = null;
        return assembly =>
        {
            targets ??= assembly.GetTypes()
                .Select(t => (t, t.GetMethod(Method, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)))
                .Where(p => p.Item2 != null).ToArray();
            foreach (var (type, reset) in targets)
            {
                try
                {
                    RuntimeHelpers.RunClassConstructor(type.TypeHandle);
                    reset.Invoke(null, null);
                }
                catch (Exception) { }
            }
        };
    }

    private sealed class Rewriter : CSharpSyntaxRewriter
    {
        public override SyntaxNode VisitClassDeclaration(ClassDeclarationSyntax node)
        {
            node = (ClassDeclarationSyntax)base.VisitClassDeclaration(node);
            if (node.TypeParameterList != null || node.Ancestors().OfType<TypeDeclarationSyntax>().Any(a => a.TypeParameterList != null)) return node;
            var body = new StringBuilder();
            var members = new List<MemberDeclarationSyntax>();
            string init = null;
            foreach (var member in node.Members)
            {
                var isStatic = member.Modifiers.Any(SyntaxKind.StaticKeyword);
                switch (member)
                {
                    case FieldDeclarationSyntax f when isStatic && !f.Modifiers.Any(SyntaxKind.ConstKeyword):
                        foreach (var v in f.Declaration.Variables)
                            body.Append(Assign(f.Declaration.Type, v.Identifier, v.Initializer));
                        members.Add(f.WithModifiers(SyntaxFactory.TokenList(f.Modifiers.Where(m => !m.IsKind(SyntaxKind.ReadOnlyKeyword)))));
                        continue;
                    case PropertyDeclarationSyntax p when isStatic && p.AccessorList != null && p.AccessorList.Accessors.All(a => a.Body == null && a.ExpressionBody == null):
                        if (p.AccessorList.Accessors.Any(a => a.IsKind(SyntaxKind.SetAccessorDeclaration)))
                            body.Append(Assign(p.Type, p.Identifier, p.Initializer));
                        break;
                    case ConstructorDeclarationSyntax c when isStatic && c.Body != null:
                        init = c.Body.ToFullString();
                        break;
                }
                members.Add(member);
            }
            if (init != null) body.Append(init);
            if (body.Length == 0) return node;
            members.Add(SyntaxFactory.ParseMemberDeclaration($"private static void {Method}() {{ {body} }}"));
            return node.WithMembers(SyntaxFactory.List(members));
        }

        private static string Assign(TypeSyntax type, SyntaxToken name, EqualsValueClauseSyntax initializer)
        {
            var value = initializer == null ? "default" : initializer.Value is InitializerExpressionSyntax a ? $"new {type}{a}" : initializer.Value.ToString();
            return $"{name.Text} = {value};\n";
        }
    }
}
