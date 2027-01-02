using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Parents typed as SObject in C# flow into concrete record types inside collection
// initializers and overloaded calls.
internal static class Wide19BCompat
{
    private const string Base = "Apex.System.SObject";

    private static bool IsBase(ITypeSymbol t) => t != null && t.ToDisplayString() == Base;

    private static bool IsRecord(ITypeSymbol t)
    {
        if (t is not INamedTypeSymbol { IsGenericType: false }) return false;
        for (var b = t.BaseType; b != null; b = b.BaseType) if (IsBase(b)) return true;
        return false;
    }

    private static string Wrap(ITypeSymbol t) => "global::Apex.System.Wide6CCompat.Downcast<" + t.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + ">(";

    private static void Put(ExpressionSyntax e, ITypeSymbol to, SemanticModel model, Dictionary<TextSpan, string> wraps)
    {
        if (IsRecord(to) && IsBase(model.GetTypeInfo(e).Type) && !e.ToString().Contains("Wide6CCompat.Downcast<")) wraps.TryAdd(e.Span, Wrap(to));
    }

    public static void Initializer(SyntaxNode node, SemanticModel model, Dictionary<TextSpan, string> wraps)
    {
        var init = node.AncestorsAndSelf().OfType<InitializerExpressionSyntax>().FirstOrDefault(i => i.IsKind(SyntaxKind.CollectionInitializerExpression));
        if (init?.Parent is not BaseObjectCreationExpressionSyntax created) return;
        if (model.GetTypeInfo(created).Type is not INamedTypeSymbol type || type.ContainingNamespace?.ToDisplayString() != "Apex.System") return;
        var args = type.TypeArguments;
        foreach (var item in init.Expressions)
        {
            if (args.Length == 1) Put(item, args[0], model, wraps);
            else if (args.Length == 2 && item is InitializerExpressionSyntax { Expressions.Count: 2 } pair)
                for (var i = 0; i < 2; i++) Put(pair.Expressions[i], args[i], model, wraps);
        }
    }

    // An outer call fails only because an initializer inside its argument did.
    public static bool Inside(SyntaxNode e, SemanticModel model, Dictionary<TextSpan, string> wraps)
    {
        var found = false;
        foreach (var init in e.DescendantNodesAndSelf().OfType<InitializerExpressionSyntax>())
        {
            if (!init.IsKind(SyntaxKind.CollectionInitializerExpression)) continue;
            Initializer(init, model, wraps);
            found |= init.DescendantNodes().OfType<ExpressionSyntax>().Any(x => wraps.TryGetValue(x.Span, out var w) && w.Contains("Wide6CCompat.Downcast<"));
        }
        return found;
    }

    public static string Argument(ExpressionSyntax e, SemanticModel model)
    {
        if (!IsBase(model.GetTypeInfo(e).Type) || e.Parent is not ArgumentSyntax { Parent: BaseArgumentListSyntax list } arg) return null;
        var index = list.Arguments.IndexOf(arg);
        var info = model.GetSymbolInfo(list.Parent);
        var methods = info.CandidateSymbols.OfType<IMethodSymbol>().ToList();
        if (methods.Count == 0 && list.Parent is InvocationExpressionSyntax call) methods.AddRange(model.GetMemberGroup(call.Expression).OfType<IMethodSymbol>());
        var targets = methods.Where(m => m.Parameters.Length == list.Arguments.Count).Select(m => m.Parameters[index].Type).Where(IsRecord)
            .Distinct<ITypeSymbol>(SymbolEqualityComparer.Default).ToList();
        return targets.Count == 1 ? Wrap(targets[0]) : null;
    }
}
