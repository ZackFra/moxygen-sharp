using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

internal static class Wide8ACompat
{
    // Versioned flow files (Name-3.flow) take their status from flowDefinitions.
    public static void ActivateVersion(string file, string fileName, string name, XElement root)
    {
        var version = Regex.Match(fileName, @"-(\d+)\.flow", RegexOptions.IgnoreCase);
        if (!version.Success || root.Elements().Any(e => e.Name.LocalName == "status")) return;
        var parent = new FileInfo(file).Directory?.Parent?.FullName;
        if (parent == null) return;
        var definition = new[] { ".flowDefinition-meta.xml", ".flowDefinition" }
            .Select(ext => Path.Combine(parent, "flowDefinitions", name + ext)).FirstOrDefault(File.Exists);
        if (definition == null) return;
        var active = MetadataXml.Load(definition).Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "activeVersionNumber")?.Value.Trim();
        if (active == version.Groups[1].Value) root.Add(new XElement(root.Name.Namespace + "status", "Active"));
    }

    private static readonly Regex Link = new(@"\G\s*\.\s*@?[A-Za-z_]\w*\s*\(");
    private static readonly Regex Compared = new(@"\G\s*[!=]=(?!=)");

    // `value?.name().contains(x) == true` stays null-safe along the whole chain.
    // Only compared chains qualify, since their result may be a nullable bool.
    public static int SafeChain(string masked, int start, int end)
    {
        var at = end;
        var dot = -1;
        for (var link = Link.Match(masked, at); link.Success; link = Link.Match(masked, at))
        {
            if (dot < 0) dot = masked.IndexOf('.', at);
            var close = SourceScanner.FindClose(masked, link.Index + link.Length - 1);
            if (close < 0) return -1;
            at = close + 1;
        }

        if (dot < 0) return -1;
        if (Compared.IsMatch(masked, at)) return dot;
        var before = masked.Substring(Math.Max(0, start - 40), Math.Min(40, start));
        return EqCall.IsMatch(before) && masked[SourceScanner.NextNonSpace(masked, Math.Min(at, masked.Length - 1))] is ',' or ')' ? dot : -1;
    }

    private static readonly Regex EqCall = new(@"ApexStdlib\.(?:Eq|Ne|Neq|NotEq)\w*\(\s*$");

    // The same chain when a user method named name() kept the plain rewrite away.
    public static TextChange? EnumSafeChain(SyntaxNode root, TextSpan span, SemanticModel model)
    {
        var node = root.FindNode(span, getInnermostNodeForTie: true);
        var access = node.AncestorsAndSelf().OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault();
        if (access == null) return null;
        ExpressionSyntax link = access.WhenNotNull;
        while (link is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax member }) link = member.Expression;
        if (link == access.WhenNotNull || link is not InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax binding } call) return null;
        if (binding.Name.Identifier.ValueText is not ("name_m" or "name") || call.ArgumentList.Arguments.Count > 0) return null;
        var type = model.GetTypeInfo(access.Expression).Type;
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n) type = n.TypeArguments[0];
        if (type?.TypeKind != TypeKind.Enum) return null;
        var safe = access.Parent is BinaryExpressionSyntax b && b.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression
            || access.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax outer } && EqCall.IsMatch(outer.Expression + "(");
        return new TextChange(TextSpan.FromBounds(access.SpanStart, call.Span.End),
            $"global::Apex.System.ApexEnumSafe.Name({access.Expression})" + (safe ? "?" : ""));
    }
}
