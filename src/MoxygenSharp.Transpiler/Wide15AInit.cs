using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Apex runs a subclass's initializers before it evaluates the arguments of super(...).
// C# evaluates base constructor arguments before any constructor body, so those initializers
// run ahead of the arguments on a stand-in object and the root constructor adopts the result.
internal static class Wide15AInit
{
    private const string Rt = "global::Apex.System.Wide15ACompat.";
    private const string Old = "global::Apex.System.Wide13ACompat.PreInit(";
    private static readonly SymbolDisplayFormat Full = SymbolDisplayFormat.FullyQualifiedFormat;

    private sealed class Cls
    {
        public ClassDeclarationSyntax Decl;
        public INamedTypeSymbol Sym;
        public Cls Base;
        public bool HasPre;
        public List<ConstructorDeclarationSyntax> Ctors;
        public bool Bridge;
        public string Type => "typeof(" + Sym.ToDisplayString(Full) + ")";
    }

    private sealed class Plan
    {
        public Cls C;
        public ConstructorDeclarationSyntax Ctor;
        public IMethodSymbol Target;
        public Plan Next;
        public bool Busy, Hook;
        public Cls Stop;
    }

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var trees = compilation.SyntaxTrees.Where(isUser).ToList();
        if (!trees.Any(t => t.GetText().ToString().Contains(Old))) return compilation;
        var models = new Dictionary<SyntaxTree, SemanticModel>();
        SemanticModel Model(SyntaxTree t) => models.TryGetValue(t, out var m) ? m : models[t] = compilation.GetSemanticModel(t);
        var edits = new Dictionary<SyntaxTree, List<TextChange>>();
        void Put(SyntaxNode n, int at, int len, string text)
        {
            if (!edits.TryGetValue(n.SyntaxTree, out var l)) edits[n.SyntaxTree] = l = new();
            l.Add(new TextChange(new TextSpan(at, len), text));
        }

        var all = new Dictionary<INamedTypeSymbol, Cls>(SymbolEqualityComparer.Default);
        var roots = new List<Cls>();
        foreach (var t in trees)
            foreach (var d in t.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                var text = d.ToString();
                var isRoot = text.Contains(Old);
                if (d.BaseList == null && !isRoot) continue;
                if (Model(t).GetDeclaredSymbol(d) is not { } s) continue;
                var c = new Cls
                {
                    Decl = d, Sym = s,
                    Ctors = d.Members.OfType<ConstructorDeclarationSyntax>().Where(x => !x.Modifiers.Any(SyntaxKind.StaticKeyword)).ToList(),
                    HasPre = d.Members.OfType<MethodDeclarationSyntax>().Any(x => x.Identifier.ValueText == "moxygenPreInit"),
                };
                all[s] = c;
                if (c.Ctors.Any(x => x.Body?.Statements.FirstOrDefault()?.ToString().StartsWith(Old) == true)) roots.Add(c);
            }
        foreach (var c in all.Values) if (c.Sym.BaseType != null && all.TryGetValue(c.Sym.BaseType, out var b)) c.Base = b;

        foreach (var root in roots)
        {
            var fam = all.Values.Where(c => { var r = c; while (r.Base != null) r = r.Base; return r == root && c != root; }).ToList();
            if (!fam.Any(c => c.Ctors.Any(x => Busy(x, Model(x.SyntaxTree))))) continue;
            if (fam.Any(c => c.Ctors.Any(x => x.Body == null || x.Initializer?.ArgumentList.Arguments.Any(a => a.NameColon != null || !a.RefKindKeyword.IsKind(SyntaxKind.None) ||
                    a.DescendantNodes().Any(n => n is DeclarationExpressionSyntax or SingleVariableDesignationSyntax or AwaitExpressionSyntax)) == true))) continue;
            if (fam.Any(Escapes)) continue;

            var plans = new Dictionary<ConstructorDeclarationSyntax, Plan>();
            var ok = true;
            foreach (var c in fam)
                foreach (var x in c.Ctors)
                {
                    var p = new Plan { C = c, Ctor = x, Busy = Busy(x, Model(x.SyntaxTree)) };
                    if (x.Initializer != null)
                    {
                        p.Target = Model(x.SyntaxTree).GetSymbolInfo(x.Initializer).Symbol as IMethodSymbol;
                        if (p.Target == null || p.Target.Parameters.Any(q => q.IsParams || q.RefKind != RefKind.None) ||
                            p.Target.Parameters.Length != x.Initializer.ArgumentList.Arguments.Count) { ok = false; break; }
                    }
                    else p.Target = c.Sym.BaseType.InstanceConstructors.FirstOrDefault(k => k.Parameters.Length == 0);
                    if (p.Target == null) { ok = false; break; }
                    plans[x] = p;
                }
            if (!ok) continue;
            foreach (var p in plans.Values)
                if (p.Target.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is ConstructorDeclarationSyntax k && plans.TryGetValue(k, out var n)) p.Next = n;

            bool Leads(Plan p, int depth = 0) => p != null && depth < 50 && (p.Busy || Leads(p.Next, depth + 1));
            bool AnyPre(Plan p)
            {
                for (var q = p; q != null; q = q.Next) if (q.C.HasPre) return true;
                return false;
            }
            if (plans.Values.Any(p => { var q = p.Next; for (var k = 0; k < 60 && q != null; k++) q = q.Next; return q != null; })) continue;
            foreach (var p in plans.Values)
                p.Hook = Leads(p) && AnyPre(p);
            // A hooked chain stays hooked down to the root.
            foreach (var p in plans.Values.Where(p => p.Hook).ToList())
                for (var q = p.Next; q != null && !q.Hook; q = q.Next) q.Hook = true;

            foreach (var p in plans.Values.Where(p => p.Hook).OrderBy(p => Chains(p.Ctor) ? 1 : 0))
            {
                p.Stop = Chains(p.Ctor) ? (p.Next?.C == p.C && p.Next.Stop != null ? p.Next.Stop : p.C.Base) : p.Next?.C ?? root;
                if (p.Ctor.Initializer == null || p.Ctor.Initializer.ArgumentList.Arguments.Count == 0)
                {
                    var b = Chains(p.Ctor) ? p.C : p.C.Base;
                    var k = b.Ctors.FirstOrDefault(x => x.ParameterList.Parameters.Count == 0);
                    if (k == null && b.Ctors.Count > 0 || k != null && (k.Modifiers.Any(SyntaxKind.PrivateKeyword) || k.Modifiers.Count == 0)) ok = false;
                    b.Bridge = true;
                }
            }
            if (!ok || !plans.Values.Any(p => p.Hook)) continue;

            foreach (var c in fam.Append(root).Where(c => c.Bridge))
            {
                var name = c.Decl.Identifier.Text;
                var extra = c.Ctors.Count == 0 ? $" public {name}() {{}} " : "";
                Put(c.Decl, c.Decl.CloseBraceToken.SpanStart, 0, $"{extra} protected {name}({Rt}Hook moxygenHook) : this() {{}} ");
            }

            foreach (var p in plans.Values.Where(p => p.Hook))
            {
                var x = p.Ctor;
                var self = Chains(x);
                var start = $"{Rt}Start({p.C.Type}, {p.Stop.Type}, {root.Type}, {(self ? p.C.Type : p.Stop.Type)})";
                var call = self ? "this" : "base";
                var args = x.Initializer?.ArgumentList.Arguments ?? default;
                if (args.Count == 0)
                {
                    if (x.Initializer != null) Put(x, x.Initializer.SpanStart, x.Initializer.Span.Length, $": {call}({start})");
                    else Put(x, x.ParameterList.Span.End, 0, $" : base({start})");
                    continue;
                }
                for (var i = 0; i < args.Count; i++)
                {
                    var e = args[i].Expression;
                    var ty = p.Target.Parameters[i].Type.ToDisplayString(Full);
                    var lead = i == 0 ? $"{Rt}First<{ty}>({start}, () => (" : $"{Rt}Then<{ty}>(() => (";
                    Put(x, e.SpanStart, 0, lead);
                    Put(x, e.Span.End, 0, "))");
                }
            }

            foreach (var x in root.Ctors)
                if (x.Body?.Statements.FirstOrDefault() is { } f && f.ToString().StartsWith(Old))
                    Put(x, f.SpanStart, Old.Length, Rt + "PreInit(");
        }

        foreach (var (t, list) in edits)
        {
            var merged = list.Select((x, i) => (x, i)).GroupBy(g => g.x.Span.Start).OrderBy(g => g.Key)
                .Select(g => new TextChange(new TextSpan(g.Key, g.Max(y => y.x.Span.Length)), string.Concat(g.OrderBy(y => y.i).Select(y => y.x.NewText))));
            compilation = compilation.ReplaceSyntaxTree(t, t.WithChangedText(t.GetText().WithChanges(merged)));
        }
        return compilation;
    }

    private static bool Chains(ConstructorDeclarationSyntax c) => c.Initializer?.IsKind(SyntaxKind.ThisConstructorInitializer) ?? false;

    private static bool Busy(ConstructorDeclarationSyntax c, SemanticModel m)
    {
        if (c.Initializer == null) return false;
        foreach (var a in c.Initializer.ArgumentList.Arguments)
            foreach (var n in a.Expression.DescendantNodesAndSelf())
                if (n is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or AssignmentExpressionSyntax ||
                    n is PostfixUnaryExpressionSyntax or PrefixUnaryExpressionSyntax && n.Kind() is SyntaxKind.PreIncrementExpression or SyntaxKind.PostIncrementExpression or SyntaxKind.PreDecrementExpression or SyntaxKind.PostDecrementExpression ||
                    n is MemberAccessExpressionSyntax ma && m.GetSymbolInfo(ma).Symbol is IPropertySymbol ||
                    n is IdentifierNameSyntax id && m.GetSymbolInfo(id).Symbol is IPropertySymbol)
                    return true;
        return false;
    }

    // Initializers that hand out the object itself cannot run on a stand-in.
    private static bool Escapes(Cls c)
    {
        foreach (var m in c.Decl.Members.OfType<MethodDeclarationSyntax>())
        {
            var n = m.Identifier.ValueText;
            if (n != "moxygenPreInit" && !n.StartsWith("moxygenInstanceInit")) continue;
            foreach (var t in m.DescendantNodes().OfType<ThisExpressionSyntax>())
                if (t.Parent is not MemberAccessExpressionSyntax) return true;
        }
        return false;
    }
}
