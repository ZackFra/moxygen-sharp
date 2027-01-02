using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MoxygenSharp.Transpiler;

internal static class Wide6CCompat
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;

    private static readonly Regex SpacedCompare = new(@"(?<![<>=!-])([<>])[ \t]*=(?!=)", I);
    private static readonly Regex SpacedClose = new(@"(?<=[\w\]]\s*>)\s+(?=>\s*(?:>\s*)*(?:\.\s*class\b|\(|\{))", I);
    private static readonly Regex EmptyInit = new(@"(?<=(?<![\w.])new\s+(?:List|Set|Map)\s*<[\w.<>,\s]*>\s*\{)\s+(?=\})", I);
    private static readonly Regex Parameter = new(@"^(?!return\b|new\b|await\b|throw\b)[A-Za-z_][\w.]*(?:<[\w.<>,\s?]*>)?(?:\[\])?\??\s+@?[A-Za-z_]\w*$", RegexOptions.Compiled);
    private static readonly Regex Loop = new(@"(?<![\w.])for\s*\(", I);
    private static readonly Regex LoopHead = new(@"^\s*(?:final\s+)?[A-Za-z_][\w.]*(?:\s*<[\w.<>,\s]*>|\s*\[\s*\])?\s+[A-Za-z_]\w*\s*:", I);

    public static string Source(string apex)
    {
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();

        // Apex accepts whitespace inside >= and <=.
        foreach (Match m in SpacedCompare.Matches(masked)) edits.Add((m.Index, m.Length, m.Groups[1].Value + "="));

        foreach (Match m in SpacedClose.Matches(masked)) edits.Add((m.Index, m.Length, ""));

        // An initializer holding only a comment is empty.
        foreach (Match m in EmptyInit.Matches(masked))
            if (!string.IsNullOrWhiteSpace(apex.Substring(m.Index, m.Length))) edits.Add((m.Index, m.Length, Regex.Replace(m.Value, @"[^\r\n]", "")));

        // Group a conditional loop source so later passes see one operand.
        if (masked.Contains('?'))
        {
            foreach (Match m in Loop.Matches(masked))
            {
                var open = m.Index + m.Length - 1;
                var close = SourceScanner.FindClose(masked, open);
                if (close < 0) continue;
                var head = masked.Substring(open + 1, close - open - 1);
                if (head.Contains(';') || !head.Contains('?')) continue;
                var decl = LoopHead.Match(head);
                if (!decl.Success) continue;
                var start = open + 1 + decl.Length;
                var body = masked.Substring(start, close - start);
                if (!Conditional(body)) continue;
                edits.Add((SourceScanner.NextNonSpace(masked, start), 0, "("));
                edits.Add((SourceScanner.PrevNonSpace(masked, close - 1) + 1, 0, ")"));
            }
        }

        return SourceScanner.Apply(apex, edits);
    }

    private static bool Conditional(string body)
    {
        var depth = 0;
        for (var i = 0; i < body.Length; i++)
        {
            var c = body[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (depth == 0 && c == '?' && (i + 1 >= body.Length || body[i + 1] is not ('.' or '?'))) return true;
        }
        return false;
    }

    // "Type name" is a parameter declaration, never an argument value.
    public static bool IsParameter(string text) => Parameter.IsMatch(text);

    // A '<' that opens no generic argument list is a comparison.
    public static bool IsComparison(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length && i < open + 400; i++)
        {
            var c = text[i];
            if (c == '<') { if (i + 1 < text.Length && text[i + 1] is '=' or '<') return i == open; depth++; }
            else if (c == '>') { if (--depth == 0) return false; }
            else if (!(SourceScanner.IsIdent(c) || char.IsWhiteSpace(c) || c is '.' or ',' or '[' or ']' or '?' or ':' or '@')) return true;
        }
        return false;
    }

    // Apex member names ignore case.
    public static Microsoft.CodeAnalysis.Text.TextChange? Recase(SyntaxNode root, Microsoft.CodeAnalysis.Text.TextSpan span, SemanticModel model)
    {
        var token = root.FindToken(span.Start);
        if (token.Parent is not IdentifierNameSyntax name || name.Parent is not MemberAccessExpressionSyntax access || access.Name != name) return null;
        if (access.Parent is InvocationExpressionSyntax call && call.Expression == access) return null;
        var type = model.GetTypeInfo(access.Expression).Type;
        if (type == null || type.TypeKind != TypeKind.Class) return null;
        var record = false;
        for (var b = type; b != null; b = b.BaseType) record |= b.ToDisplayString() == "Apex.System.SObject";
        if (!record) return null;
        for (var t = type; t != null; t = t.BaseType)
        {
            var hits = t.GetMembers().Where(m => m is IPropertySymbol or IFieldSymbol && !m.IsStatic && m.DeclaredAccessibility == Accessibility.Public
                && string.Equals(m.Name, token.ValueText, StringComparison.OrdinalIgnoreCase)).Select(m => m.Name).Distinct().ToList();
            if (hits.Count == 1) return new Microsoft.CodeAnalysis.Text.TextChange(token.Span, hits[0]);
            if (hits.Count > 1) return null;
        }
        return null;
    }

    // A relationship typed as SObject in C# flows into its concrete type.
    // A typed list that several overloads accept through conversions belongs to the List<Object> one.
    public static ExpressionSyntax ObjectListArgument(SyntaxNode node, SemanticModel model)
    {
        var call = node.FirstAncestorOrSelf<InvocationExpressionSyntax>();
        if (call == null) return null;
        var methods = model.GetSymbolInfo(call).CandidateSymbols.OfType<IMethodSymbol>().ToArray();
        var args = call.ArgumentList.Arguments;
        for (var i = 0; i < args.Count; i++)
        {
            if (model.GetTypeInfo(args[i].Expression).Type is not INamedTypeSymbol { Name: "List", TypeArguments.Length: 1 } type) continue;
            var item = type.TypeArguments[0];
            if (item.SpecialType is SpecialType.System_Object or SpecialType.System_String) continue;
            var accepted = methods.Where(m => m.Parameters.Length == args.Count).Select(m => m.Parameters[i].Type.ToDisplayString()).Distinct().ToArray();
            if (accepted.Length > 1 && accepted.Contains("Apex.System.List<object>") && !accepted.Contains(type.ToDisplayString())) return args[i].Expression;
        }
        return null;
    }

    public static string Conversion(string from, string to, ExpressionSyntax expr, SemanticModel model)
    {
        if (from != "Apex.System.SObject" || to.Contains('<') || !to.Contains('.')) return null;
        var target = model.GetTypeInfo(expr).ConvertedType;
        for (var b = target?.BaseType; b != null; b = b.BaseType)
            if (b.ToDisplayString() == "Apex.System.SObject" && target.ToDisplayString() == to)
                return "global::Apex.System.Wide6CCompat.Downcast<global::" + to + ">(";
        return to.StartsWith("Apex.SObjects.") ? "global::Apex.System.Wide6CCompat.Downcast<global::" + to + ">(" : null;
    }
}

public static partial class CustomObjectSupport
{
    private static readonly Regex PersonField = new(@"\b[A-Za-z]\w*__p[cr]\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Person accounts expose Contact custom fields on Account as Name__pc.
    private static void MirrorPersonFields(Dictionary<string, CustomObject> found, IEnumerable<string> sources)
    {
        if (sources == null || !found.TryGetValue("Contact", out var contact)) return;
        if (!sources.Any(s => s != null && s.Contains("__p", StringComparison.OrdinalIgnoreCase) && PersonField.IsMatch(s))) return;
        var account = Get(found, "Account");
        foreach (var f in contact.Fields.Where(f => f.Name.EndsWith("__c", StringComparison.OrdinalIgnoreCase)))
        {
            var name = f.Name[..^3] + "__pc";
            if (account.Fields.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) continue;
            account.Fields.Add(new CustomField
            {
                Name = name, Type = f.Type, ReferenceTo = f.ReferenceTo, PicklistValues = f.PicklistValues, PicklistLabels = f.PicklistLabels,
                PicklistDefault = f.PicklistDefault, PicklistActive = f.PicklistActive, Formula = f.Formula, TreatBlanksAsZero = f.TreatBlanksAsZero,
                Scale = f.Scale, ReturnType = f.ReturnType, DescribeMetadata = f.DescribeMetadata
            });
        }
    }
}
