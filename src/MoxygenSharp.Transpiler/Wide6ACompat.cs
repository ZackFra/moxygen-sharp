using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace MoxygenSharp.Transpiler;

internal static class Wide6ACompat
{
    // `value?.name()` on an enum beside a user method named name().
    public static TextChange? EnumSafeCall(SyntaxNode root, TextSpan span, SemanticModel model)
    {
        var node = root.FindNode(span, getInnermostNodeForTie: true);
        var access = node.AncestorsAndSelf().OfType<ConditionalAccessExpressionSyntax>().FirstOrDefault();
        if (access?.WhenNotNull is not InvocationExpressionSyntax { Expression: MemberBindingExpressionSyntax binding } call) return null;
        var helper = binding.Name.Identifier.ValueText switch { "name_m" or "name" => "Name", "ordinal_m" or "ordinal" => "Ordinal", _ => null };
        if (helper == null || call.ArgumentList.Arguments.Count > 0) return null;
        var type = model.GetTypeInfo(access.Expression).Type;
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } n) type = n.TypeArguments[0];
        if (type?.TypeKind != TypeKind.Enum) return null;
        return new TextChange(access.Span, $"global::Apex.System.ApexEnumSafe.{helper}({access.Expression})");
    }

    // A lowercase variable named like a catalog object, such as `SiteInfo site`, keeps its member access.
    public static bool IsVariable(string masked, string word, string type)
    {
        if (word == type) return false;
        foreach (Match d in Regex.Matches(masked, @"(?<![\w.])([A-Za-z_][\w.]*)(?:<[\w.<>,\s]*>)?\s+" + Regex.Escape(word) + @"\s*[=;,):]"))
            if (d.Groups[1].Value.ToLowerInvariant() is not ("return" or "new" or "else" or "throw" or "from" or "select" or "insert" or "update" or "delete" or "upsert")) return true;
        return false;
    }
}
