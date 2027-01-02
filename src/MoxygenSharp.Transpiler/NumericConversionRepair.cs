using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

// Apex converts freely between Double and Decimal and mixes them in one expression,
// while C# rejects raw double/decimal pairs and some wrapper combinations. This pass
// asks the compiler where such a mismatch occurs and inserts the matching conversion,
// so code that already compiles is left untouched.
public static class NumericConversionRepair
{
    private const string Rt = "global::Apex.System.";
    private static readonly HashSet<string> Codes = new() { "CS0029", "CS0266", "CS1503", "CS0019", "CS0034", "CS0121", "CS0172", "CS0173", "CS0023", "CS9342", "CS1061", "CS0117", "CS1950", "CS0220", "CS0020", "CS0030" };
    private static readonly Regex Quoted = new(@"'([^']*)'", RegexOptions.Compiled);
    private static readonly HashSet<string> MathCalls = new() { "min", "max", "mod", "round", "roundToLong", "abs", "pow", "atan2", "floor", "ceil", "rint" };

    private enum Kind { None, Int, Long, Double, Decimal, Bool }

    private readonly record struct Num(Kind Kind, bool Wrapped, bool Nullable)
    {
        public bool Number => Kind is Kind.Int or Kind.Long or Kind.Double or Kind.Decimal;
        public string Wrapper => Rt + "ApexBoxing.To" + (Kind == Kind.Int ? "Integer" : Kind.ToString()) + "(";
    }

    public static bool Handles(Diagnostic d) => Codes.Contains(d.Id);

    public static void ApplyToDirectory(string dir, IEnumerable<string> userFiles, IEnumerable<MetadataReference> references = null)
    {
        var user = new HashSet<string>(userFiles.Select(Path.GetFullPath));
        if (user.Count == 0) return;
        references ??= SiblingReferences();
        if (references == null) return;
        // C# 14 rebinds a member named "field" inside property accessors, a common Apex name.
        var options = new CSharpParseOptions(LanguageVersion.CSharp13);
        var trees = Directory.GetFiles(dir, "*.cs").Select(Path.GetFullPath)
            .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), options, f))
            .Where(t => !t.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error)).ToList();
        var compilation = CSharpCompilation.Create("UserApex", trees, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, warningLevel: 0, concurrentBuild: true));
        var errors = Errors(compilation);
        var fixedUp = Repair(compilation, ref errors, t => user.Contains(t.FilePath));
        fixedUp = ConcatenationText.Apply(fixedUp, t => user.Contains(t.FilePath));
        if (fixedUp == compilation) return;
        var before = new HashSet<SyntaxTree>(trees);
        foreach (var tree in fixedUp.SyntaxTrees)
            if (!before.Contains(tree)) File.WriteAllText(tree.FilePath, tree.GetText().ToString());
    }

    private static List<Diagnostic> Errors(Compilation c) => c.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    // The standalone transpiler finds the runtime built beside it in the same checkout.
    private static List<MetadataReference> SiblingReferences()
    {
        var home = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        var runtime = Path.Combine(home, "MoxygenSharp.Runtime.dll");
        var engine = Path.Combine(home, "MoxygenSharp.Moxygen.dll");
        if (!File.Exists(runtime) || !File.Exists(engine))
        {
            var tfm = Path.GetFileName(home);
            var config = Path.GetFileName(Path.GetDirectoryName(home));
            var src = Path.GetFullPath(Path.Combine(home, "..", "..", "..", ".."));
            runtime = Path.Combine(src, "MoxygenSharp.Runtime", "bin", config, tfm, "MoxygenSharp.Runtime.dll");
            engine = Path.Combine(src, "MoxygenSharp.Moxygen", "bin", config, tfm, "MoxygenSharp.Moxygen.dll");
            if (!File.Exists(runtime) || !File.Exists(engine)) return null;
        }
        var libs = Directory.GetFiles(Path.GetDirectoryName(engine), "*.dll").ToList();
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location);
        var packs = Path.GetFullPath(Path.Combine(runtimeDir, "..", "..", "..", "packs", "Microsoft.NETCore.App.Ref"));
        var pack = Directory.Exists(packs)
            ? Directory.GetDirectories(packs).Where(d => Directory.Exists(Path.Combine(d, "ref", "net10.0")))
                .OrderByDescending(d => Version.TryParse(Path.GetFileName(d).Split('-')[0], out var v) ? v : new Version()).FirstOrDefault()
            : null;
        var framework = pack != null
            ? Directory.GetFiles(Path.Combine(pack, "ref", "net10.0"), "*.dll")
            : ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Where(f => Path.GetDirectoryName(f) == runtimeDir).ToArray();
        return framework.Concat(libs).Select(f => (MetadataReference)MetadataReference.CreateFromFile(f)).ToList();
    }

    public static CSharpCompilation Repair(CSharpCompilation compilation, ref List<Diagnostic> errors, Func<SyntaxTree, bool> isUser)
    {
        for (var round = 0; round < 8; round++)
        {
            var groups = errors.Where(e => Handles(e) && e.Location.SourceTree is { } t && isUser(t)).GroupBy(e => e.Location.SourceTree).ToList();
            if (groups.Count == 0) break;
            var next = compilation;
            var replaced = new List<(SyntaxTree Old, SyntaxTree New)>();
            foreach (var g in groups)
            {
                var model = compilation.GetSemanticModel(g.Key);
                var root = g.Key.GetRoot();
                var wraps = new Dictionary<TextSpan, string>();
                var renames = new Dictionary<int, TextChange>();
                foreach (var d in g)
                {
                    if (d.Id is "CS1061" or "CS0117")
                    {
                        if ((Wide6ACompat.EnumSafeCall(root, d.Location.SourceSpan, model) ?? Wide8ACompat.EnumSafeChain(root, d.Location.SourceSpan, model) ?? Wide5CCompat.Unrename(root, d.Location.SourceSpan) ?? Wide6CCompat.Recase(root, d.Location.SourceSpan, model)) is { } r) renames[r.Span.Start] = r;
                        continue;
                    }
                    try { Fix(d, root, model, wraps); }
                    catch (Exception) { }
                }
                if (wraps.Count == 0 && renames.Count == 0) continue;
                var text = g.Key.GetText();
                var edits = new List<(int At, int Order, string Text)>();
                var changesDrop = new List<TextChange>();
                foreach (var (span, prefix) in wraps)
                {
                    if (prefix == Wide5BCompat.DropPlus) { changesDrop.Add(new TextChange(span, "")); continue; }
                    edits.Add((span.Start, 1_000_000_000 - span.Length, prefix));
                    edits.Add((span.End, -1_000_000_000 + span.Length, ")"));
                }
                var changes = edits.GroupBy(e => e.At).OrderBy(e => e.Key)
                    .Select(e => new TextChange(new TextSpan(e.Key, 0), string.Concat(e.OrderBy(x => x.Order).Select(x => x.Text))))
                    .Concat(renames.Values).Concat(changesDrop).OrderBy(c => c.Span.Start).ThenBy(c => c.Span.Length);
                var tree = g.Key.WithChangedText(text.WithChanges(changes));
                next = next.ReplaceSyntaxTree(g.Key, tree);
                replaced.Add((g.Key, tree));
            }
            if (replaced.Count == 0) break;
            var after = Errors(next);
            // Keep a file's repairs only when they reduce its errors.
            var oldCount = errors.Where(e => e.Location.SourceTree != null).GroupBy(e => e.Location.SourceTree).ToDictionary(g => g.Key, g => g.Count());
            var newCount = after.Where(e => e.Location.SourceTree != null).GroupBy(e => e.Location.SourceTree).ToDictionary(g => g.Key, g => g.Count());
            var reverted = false;
            var kept = 0;
            foreach (var (o, n) in replaced)
            {
                var was = oldCount.GetValueOrDefault(o);
                var now = newCount.GetValueOrDefault(n);
                if (now < was || (now == was && round < 4 && after.Any(e => e.Location.SourceTree == n && Handles(e)))) { kept++; continue; }
                next = next.ReplaceSyntaxTree(n, o);
                reverted = true;
            }
            if (kept == 0) break;
            compilation = next;
            errors = reverted ? Errors(compilation) : after;
        }
        return compilation;
    }

    private static Num Parse(string type)
    {
        type = type.Replace("Apex.System.", "");
        var nullable = type.EndsWith('?');
        if (nullable) type = type[..^1];
        return type switch
        {
            "int" => new(Kind.Int, false, nullable),
            "long" => new(Kind.Long, false, nullable),
            "double" => new(Kind.Double, false, nullable),
            "decimal" => new(Kind.Decimal, false, nullable),
            "bool" => new(Kind.Bool, false, nullable),
            "ApexInteger" => new(Kind.Int, true, true),
            "ApexLong" => new(Kind.Long, true, true),
            "ApexDouble" => new(Kind.Double, true, true),
            "ApexDecimal" => new(Kind.Decimal, true, true),
            "ApexBoolean" => new(Kind.Bool, true, true),
            _ => default
        };
    }

    private static Num Of(ITypeSymbol t) => t == null ? default : Parse(t.ToDisplayString());
    private static Num TypeOf(SemanticModel m, ExpressionSyntax e) => Of(m.GetTypeInfo(e).Type);

    private static string Conversion(Num from, Num to)
    {
        if (from.Kind == Kind.Bool && to.Kind == Kind.Bool)
        {
            if (to.Wrapped) return to.Wrapper;
            return to.Nullable ? null : Rt + "ApexBoxing.Truth(";
        }
        if (!from.Number || !to.Number) return null;
        // Apex widens implicitly; only Double and Decimal convert both ways.
        var fractional = from.Kind is Kind.Double or Kind.Decimal && to.Kind is Kind.Double or Kind.Decimal;
        if (!fractional && from.Kind > to.Kind) return null;
        return to.Wrapper;
    }

    private static void Fix(Diagnostic d, SyntaxNode root, SemanticModel model, Dictionary<TextSpan, string> wraps)
    {
        var node = root.FindNode(d.Location.SourceSpan, getInnermostNodeForTie: true);
        var q = Quoted.Matches(d.GetMessage(CultureInfo.InvariantCulture)).Select(m => m.Groups[1].Value).ToArray();
        if (Wide23CCompat.Repair(d.Id, q, node, model, wraps)) return;
        switch (d.Id)
        {
            case "CS0029" or "CS0266" or "CS1503" when q.Length == 2:
            {
                var from = Parse(q[0]);
                var to = Parse(q[1]);
                var prefix = Conversion(from, to);
                var expr = Expression(node);
                if (expr == null) return;
                if (d.Id == "CS1503" && expr.AncestorsAndSelf().OfType<ArgumentSyntax>().FirstOrDefault() is { } arg && arg.Span.Contains(node.Span))
                    expr = arg.Expression;
                if (expr is AssignmentExpressionSyntax a && a.IsKind(SyntaxKind.SimpleAssignmentExpression)) expr = a.Right;
                if (prefix == null && Wide19BCompat.Inside(node.FirstAncestorOrSelf<StatementSyntax>() ?? (SyntaxNode)expr, model, wraps)) return;
                expr = Wide19CCompat.CompoundTarget(expr);
                prefix ??= Wide5CCompat.Conversion(q[0], q[1], expr) ?? Wide5BCompat.Widen(q[0], q[1]) ?? Wide6CCompat.Conversion(q[0], q[1], expr, model);
                if (d.Id == "CS1503" && q[0] == "Apex.System.SObject") prefix ??= Wide19BCompat.Argument(expr, model);
                if (prefix == null) return;
                wraps.TryAdd(expr.Span, prefix);
                return;
            }
            case "CS1950":
                Wide19BCompat.Initializer(node, model, wraps);
                return;
            case "CS0220":
                if (node.FirstAncestorOrSelf<ExpressionSyntax>() is { } over) wraps.TryAdd(over.Span, "unchecked(");
                return;
            case "CS0023":
            {
                // Apex accepts a unary plus on a String.
                if (node.FirstAncestorOrSelf<PrefixUnaryExpressionSyntax>() is { } plus && plus.IsKind(SyntaxKind.UnaryPlusExpression)
                    && model.GetTypeInfo(plus.Operand).Type?.SpecialType == SpecialType.System_String)
                {
                    wraps.TryAdd(plus.OperatorToken.Span, Wide5BCompat.DropPlus);
                    return;
                }
                if (node.FirstAncestorOrSelf<PrefixUnaryExpressionSyntax>() is { } u && u.IsKind(SyntaxKind.LogicalNotExpression) && TypeOf(model, u.Operand).Kind == Kind.Bool)
                    wraps.TryAdd(u.Operand.Span, Rt + "ApexBoxing.Truth(");
                return;
            }
            case "CS0019" or "CS0034":
            {
                var bin = node.FirstAncestorOrSelf<BinaryExpressionSyntax>();
                if (bin == null) return;
                var l = TypeOf(model, bin.Left);
                var r = TypeOf(model, bin.Right);
                if (q.Length == 3) { if (l.Kind == Kind.None) l = Parse(q[1]); if (r.Kind == Kind.None) r = Parse(q[2]); }
                if (l.Kind == Kind.Bool && r.Kind == Kind.Bool && bin.Kind() is SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression)
                {
                    if (l.Nullable) wraps.TryAdd(bin.Left.Span, Rt + "ApexBoxing.Truth(");
                    if (r.Nullable) wraps.TryAdd(bin.Right.Span, Rt + "ApexBoxing.Truth(");
                    return;
                }
                if (!l.Number || !r.Number) return;
                if (l.Kind == Kind.Decimal || r.Kind == Kind.Decimal)
                {
                    var side = l.Kind == Kind.Decimal ? bin.Left : bin.Right;
                    var kind = l.Kind == Kind.Decimal ? l : r;
                    if (kind.Wrapped) side = side == bin.Left ? bin.Right : bin.Left;
                    wraps.TryAdd(side.Span, Rt + "ApexBoxing.ToDecimal(");
                }
                else wraps.TryAdd(bin.Left.Span, (l.Kind >= r.Kind ? l : r).Wrapper);
                return;
            }
            case "CS0172" or "CS0173" or "CS9342":
            {
                var c = d.Id == "CS9342" ? Wide5CCompat.AmbiguousConditional(node) : node.FirstAncestorOrSelf<ConditionalExpressionSyntax>();
                if (c == null) return;
                var l = TypeOf(model, c.WhenTrue);
                var r = TypeOf(model, c.WhenFalse);
                if (l.Kind == Kind.Bool && r.Kind == Kind.Bool)
                {
                    wraps.TryAdd(c.WhenTrue.Span, l.Wrapper);
                    wraps.TryAdd(c.WhenFalse.Span, r.Wrapper);
                    return;
                }
                if (!l.Number || !r.Number) return;
                var target = TypeOf(model, c);
                var outer = Of(model.GetTypeInfo(c).ConvertedType);
                if (d.Id == "CS9342" && c.Parent is AssignmentExpressionSyntax assign) outer = TypeOf(model, assign.Left);
                if (outer.Number && outer.Kind >= (l.Kind > r.Kind ? l.Kind : r.Kind) || outer.Kind is Kind.Double or Kind.Decimal) target = outer;
                else target = l.Kind > r.Kind ? l : r;
                wraps.TryAdd(c.WhenTrue.Span, target.Wrapper);
                wraps.TryAdd(c.WhenFalse.Span, target.Wrapper);
                return;
            }
            case "CS0121" when q.Length > 0 && q[0].Contains("ApexBoxing.To"):
            {
                var call = node.FirstAncestorOrSelf<InvocationExpressionSyntax>();
                if (call?.ArgumentList.Arguments.Count == 1) wraps.TryAdd(call.ArgumentList.Arguments[0].Expression.Span, "((object)");
                return;
            }
            case "CS0121" when q.Length > 1 && q.Any(c => c.Contains("Apex.System.List<object>")):
            {
                if (Wide6CCompat.ObjectListArgument(node, model) is { } list) wraps.TryAdd(list.Span, "((global::Apex.System.List<object>)");
                return;
            }
            case "CS0121" when q.Length > 0 && q[0].Contains("Math."):
            {
                var call = node.FirstAncestorOrSelf<InvocationExpressionSyntax>();
                if (call?.Expression is not MemberAccessExpressionSyntax access || !MathCalls.Contains(access.Name.Identifier.ValueText)) return;
                var args = call.ArgumentList.Arguments.Select(a => a.Expression).ToArray();
                var kinds = args.Select(a => TypeOf(model, a)).ToArray();
                if (kinds.Any(k => !k.Number)) return;
                var name = access.Name.Identifier.ValueText;
                for (var i = 0; i < args.Length; i++)
                {
                    var k = kinds[i];
                    if (name is "pow" or "atan2") k = new Num(Kind.Double, true, true);
                    else if (name == "mod" && kinds.Any(x => x.Kind is Kind.Decimal or Kind.Double)) k = new Num(Kind.Double, true, true);
                    else if (name == "mod" && kinds.Any(x => x.Kind == Kind.Long)) k = new Num(Kind.Long, true, true);
                    wraps.TryAdd(args[i].Span, k.Wrapper);
                }
                return;
            }
        }
    }

    private static ExpressionSyntax Expression(SyntaxNode node) => node switch
    {
        ArgumentSyntax a => a.Expression,
        EqualsValueClauseSyntax e => e.Value,
        ReturnStatementSyntax r => r.Expression,
        ArrowExpressionClauseSyntax a => a.Expression,
        ExpressionSyntax e => e,
        _ => node.FirstAncestorOrSelf<ExpressionSyntax>()
    };
}
