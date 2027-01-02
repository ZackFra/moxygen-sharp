using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

internal static partial class LanguageCompatSupport
{
    // Marks the initializers moved into an explicit constructor of a subclass.
    private static string EarlyInitMark(TypeDecl type, string moved, int blocks)
    {
        if (!Regex.IsMatch(type.Header, @"\bextends\b", RegexOptions.IgnoreCase)) return "";
        var count = blocks + (moved == null ? 0 : CountMoved(moved));
        return $" Wide13ACompat.Early({count});";
    }

    private static bool PlainEarlyInit(TypeDecl type) =>
        Regex.IsMatch(type.Header, @"\bextends\b", RegexOptions.IgnoreCase) &&
        !Regex.IsMatch(type.Header, @"\bextends\s+(?:System\.)?Exception\b", RegexOptions.IgnoreCase) &&
        type.Members.Any(f => !f.IsMethod && f.Body < 0 && f.Name != null && !f.Has("static") && f.Header.Contains('=') &&
            !Regex.IsMatch(f.Header, @"=\s*null\s*$", RegexOptions.IgnoreCase)) &&
        type.Members.Any(c => c.IsMethod && c.Body >= 0 && string.IsNullOrEmpty(c.Type) && string.Equals(c.Name, type.Name, StringComparison.OrdinalIgnoreCase));

    // C# auto-properties need a getter.
    private static string SetOnlyProperties(string apex)
    {
        if (apex.IndexOf("set", StringComparison.OrdinalIgnoreCase) < 0) return apex;
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match x in Regex.Matches(m, @"[\w>\]]\s+\w+\s*\{\s*(?:(?:private|protected|public|global)\s+)?(set)\s*;\s*\}", RegexOptions.IgnoreCase))
            edits.Add((x.Groups[1].Index + 3, 1, "; get;"));
        return edits.Count == 0 ? apex : Apply(apex, edits);
    }

    private static int CountMoved(string moved)
    {
        var m = SourceScanner.Mask(moved, false);
        int depth = 0, n = 0;
        foreach (var ch in m)
        {
            if (ch is '(' or '[' or '{') depth++;
            else if (ch is ')' or ']' or '}') depth--;
            else if (ch == ';' && depth == 0) n++;
        }
        return n;
    }
}

// A subclass with an explicit constructor runs its initializers before its base class does.
// The root of such a hierarchy calls them first thing in its constructors.
internal static class Wide13AInit
{
    private const string Rt = "global::Apex.System.Wide13ACompat.";
    private const string Pre = "moxygenPreInit";

    private sealed class Info
    {
        public ClassDeclarationSyntax Decl;
        public INamedTypeSymbol Sym;
        public Info Root;
        public List<ConstructorDeclarationSyntax> Ctors;
        public List<(ConstructorDeclarationSyntax C, int Count)> Marked = new();
        public bool Implicit;
        public bool Ok = true;
    }

    private static int Mark(StatementSyntax s) =>
        s is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax a, ArgumentList.Arguments.Count: 1 } call } &&
        a.Name.Identifier.ValueText == "Early" && a.Expression.ToString().EndsWith("Wide13ACompat") &&
        call.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax { Token.Value: int n } ? n : -1;

    private static bool Chains(ConstructorDeclarationSyntax c) => c.Initializer?.IsKind(SyntaxKind.ThisConstructorInitializer) ?? false;
    private static bool Blank(ExpressionSyntax v) => v == null || v.IsKind(SyntaxKind.NullLiteralExpression) || v.IsKind(SyntaxKind.DefaultLiteralExpression) || v is DefaultExpressionSyntax;
    private static bool Instance(MemberDeclarationSyntax m) => !m.Modifiers.Any(SyntaxKind.StaticKeyword) && !m.Modifiers.Any(SyntaxKind.ConstKeyword);

    public static CSharpCompilation Apply(CSharpCompilation compilation, Func<SyntaxTree, bool> isUser)
    {
        var trees = compilation.SyntaxTrees.Where(isUser).ToList();
        var markedTrees = trees.Where(t => t.GetText().ToString().Contains("Wide13ACompat.Early(")).ToList();
        if (markedTrees.Count == 0) return compilation;
        var models = new Dictionary<SyntaxTree, SemanticModel>();
        SemanticModel Model(SyntaxTree t) => models.TryGetValue(t, out var m) ? m : models[t] = compilation.GetSemanticModel(t);
        var edits = new Dictionary<SyntaxTree, List<TextChange>>();
        void Put(SyntaxTree t, int at, int len, string text)
        {
            if (!edits.TryGetValue(t, out var l)) edits[t] = l = new();
            l.Add(new TextChange(new TextSpan(at, len), text));
        }

        var infos = new Dictionary<INamedTypeSymbol, Info>(SymbolEqualityComparer.Default);
        Info Get(INamedTypeSymbol s)
        {
            if (s == null) return null;
            if (infos.TryGetValue(s, out var i)) return i;
            if (s.DeclaringSyntaxReferences.Length != 1 || s.DeclaringSyntaxReferences[0].GetSyntax() is not ClassDeclarationSyntax d || !isUser(d.SyntaxTree)) return null;
            i = new Info { Decl = d, Sym = s, Ctors = d.Members.OfType<ConstructorDeclarationSyntax>().Where(c => Instance(c)).ToList() };
            i.Implicit = i.Ctors.Count == 0 || i.Ctors.Count == 1 && i.Ctors[0].Body?.Statements.FirstOrDefault()?.ToString().Contains("Wide11ACompat.InitBegin") == true;
            if (d.Modifiers.Any(SyntaxKind.PartialKeyword) || s.IsGenericType || d.ParameterList != null || d.OpenBraceToken.IsMissing) i.Ok = false;
            foreach (var c in i.Ctors)
            {
                if (c.Body == null) { i.Ok = false; continue; }
                if (c.Body.Statements.FirstOrDefault() is { } f && Mark(f) is var n and >= 0)
                {
                    if (n + 1 > c.Body.Statements.Count || c.Body.Statements.Skip(1).Take(n).Any(x => Name(x) == null)) i.Ok = false;
                    else i.Marked.Add((c, n));
                }
                else if (!Chains(c) && i.Marked.Count > 0) i.Ok = false;
            }
            if (i.Marked.Count > 0 && i.Ctors.Any(c => !Chains(c) && !i.Marked.Any(x => x.C == c))) i.Ok = false;
            if (d.Members.OfType<PropertyDeclarationSyntax>().Any(p => Instance(p) && !Blank(p.Initializer?.Value))) i.Ok = false;
            if (d.Members.OfType<EventFieldDeclarationSyntax>().Any()) i.Ok = false;
            infos[s] = i;
            return i;
        }

        var roots = new HashSet<Info>();
        foreach (var t in markedTrees)
            foreach (var d in t.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                var i = Get(Model(t).GetDeclaredSymbol(d));
                if (i == null || i.Marked.Count == 0) continue;
                var r = i;
                while (r != null && r.Sym.BaseType?.SpecialType != SpecialType.System_Object) r = Get(r.Sym.BaseType);
                if (r == null || r == i) continue;
                roots.Add(r);
            }

        var families = new Dictionary<Info, List<Info>>();
        if (roots.Count > 0)
        {
            foreach (var r in roots) families[r] = new() { r };
            foreach (var t in trees)
            {
                if (!Regex.IsMatch(t.GetText().ToString(), @"\bclass\s+@?\w+\s*:")) continue;
                foreach (var d in t.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
                {
                    if (d.BaseList == null) continue;
                    var s = Model(t).GetDeclaredSymbol(d);
                    if (s == null) continue;
                    var top = s;
                    while (top.BaseType != null && top.BaseType.SpecialType != SpecialType.System_Object) top = top.BaseType;
                    if (top == s || !infos.TryGetValue(top, out var r) || !families.TryGetValue(r, out var fam)) continue;
                    var i = Get(s);
                    if (i == null) { r.Ok = false; continue; }
                    fam.Add(i);
                }
            }
        }

        var done = new HashSet<StatementSyntax>();
        foreach (var (root, fam) in families)
        {
            if (fam.Any(i => !i.Ok) || root.Ctors.Any(c => c.AttributeLists.Count > 0 && c.AttributeLists.ToString().Contains("ApexSharpGenerated"))) continue;
            if (root.Ctors.Count > 0 && root.Ctors.All(Chains)) continue;
            foreach (var i in fam)
            {
                var t = i.Decl.SyntaxTree;
                var fields = i.Decl.Members.OfType<FieldDeclarationSyntax>().Where(Instance).ToList();
                var pos = new Dictionary<string, int>();
                foreach (var f in fields) foreach (var v in f.Declaration.Variables) pos[v.Identifier.ValueText] = v.SpanStart;
                foreach (var m in i.Decl.Members.OfType<MethodDeclarationSyntax>()) if (m.Identifier.ValueText.StartsWith("moxygenInstanceInit")) pos[m.Identifier.ValueText] = m.SpanStart;

                var steps = new List<(int At, string Text)>();
                foreach (var f in fields)
                {
                    var any = false;
                    foreach (var v in f.Declaration.Variables)
                    {
                        var value = v.Initializer?.Value;
                        if (Blank(value)) continue;
                        var text = value is InitializerExpressionSyntax ? $"new {f.Declaration.Type}{value}" : value.ToString();
                        var from = v.Identifier.Span.End;
                        Put(t, from, v.Initializer.Span.End - from, "");
                        steps.Add((v.SpanStart, $"this.{v.Identifier.Text} = {text};"));
                        any = true;
                    }
                    if (any && i != root && !i.Implicit)
                        foreach (var mod in f.Modifiers.Where(x => x.IsKind(SyntaxKind.ReadOnlyKeyword))) Put(t, mod.SpanStart, mod.Span.Length, "");
                }

                if (i == root)
                {
                    var body = $" {Rt}PreInit(this, typeof({i.Decl.Identifier.Text})); {string.Join(" ", steps.Select(s => s.Text))} ";
                    if (i.Ctors.Count == 0) Put(t, i.Decl.CloseBraceToken.SpanStart, 0, $" public {i.Decl.Identifier.Text}() {{{body}}} ");
                    foreach (var c in i.Ctors.Where(c => !Chains(c))) Put(t, c.Body.OpenBraceToken.Span.End, 0, body);
                }
                else if (i.Implicit)
                {
                    if (steps.Count == 0) continue;
                    var body = " " + string.Join(" ", steps.Select(s => s.Text)) + " ";
                    if (i.Ctors.Count == 0) Put(t, i.Decl.CloseBraceToken.SpanStart, 0, $" public {i.Decl.Identifier.Text}() {{{body}}} ");
                    else
                    {
                        // Keep the marker first so later passes still see an implicit constructor.
                        var first = i.Ctors[0].Body.Statements[0];
                        Put(t, first.Span.End, 0, body);
                    }
                }
                else
                {
                    if (i.Marked.Count > 0)
                    {
                        var (c0, n0) = i.Marked[0];
                        foreach (var s in c0.Body.Statements.Skip(1).Take(n0))
                            steps.Add((pos.TryGetValue(Name(s), out var at) ? at : int.MaxValue, s.ToString()));
                        foreach (var (c, n) in i.Marked)
                        {
                            var st = c.Body.Statements;
                            done.Add(st[0]);
                            Put(t, st[0].SpanStart, st[n].Span.End - st[0].SpanStart, "");
                        }
                    }
                    if (steps.Count == 0) continue;
                    Put(t, i.Decl.CloseBraceToken.SpanStart, 0, $" private void {Pre}() {{ {string.Join(" ", steps.OrderBy(s => s.At).Select(s => s.Text))} }} ");
                }
            }
        }

        foreach (var t in markedTrees)
            foreach (var s in t.GetRoot().DescendantNodes().OfType<ExpressionStatementSyntax>())
                if (!done.Contains(s) && Mark(s) >= 0) Put(t, s.SpanStart, s.Span.Length, "");

        foreach (var (t, list) in edits)
        {
            var merged = list.GroupBy(x => x.Span.Start).OrderBy(g => g.Key).Select(g => new TextChange(new TextSpan(g.Key, g.Max(x => x.Span.Length)), string.Concat(g.Select(x => x.NewText))));
            compilation = compilation.ReplaceSyntaxTree(t, t.WithChangedText(t.GetText().WithChanges(merged)));
        }
        return compilation;
    }

    private static string Name(StatementSyntax s) => (s as ExpressionStatementSyntax)?.Expression switch
    {
        AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } a } => a.Name.Identifier.ValueText,
        InvocationExpressionSyntax { Expression: IdentifierNameSyntax i } when i.Identifier.ValueText.StartsWith("moxygenInstanceInit") => i.Identifier.ValueText,
        _ => null
    };
}
