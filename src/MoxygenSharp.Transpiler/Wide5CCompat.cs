using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace MoxygenSharp.Transpiler;

internal static class Wide5CCompat
{
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private const string Rt = "global::Apex.System.";

    private static readonly Regex Hours = new(@"(?<![\w.])System\s*\.\s*(?=BusinessHours\s*\.)", I);
    private static readonly Regex ShadowedLevel = new(@"(?<![\w.])accessLevel\b", RegexOptions.Compiled);
    private static readonly Regex Level = new(@"(?<![\w.])AccessLevel(?=\s*\.\s*(?:USER_MODE|SYSTEM_MODE)\b)", I);
    private static readonly Regex Index = new(@"(?<=[\w)\]]\s*)\[(?!\s*(?:select|find)\b)", I);
    private static readonly Regex ToStringDecl = new(@"(?<=\bstring\s+)tostring(?=\s*\(\s*\))", I);
    private static readonly Regex FieldToken = new(@"(?<=(?<![\w.])[A-Za-z_]\w*\s*)\.\s*fields\s*(?=\.\s*[A-Za-z_]\w*\b(?!\s*[.(]))", I);
    private static readonly Regex FieldOwner = new(@"(?<![\w.])([A-Za-z_]\w*)\s*$", I);

    private static readonly Regex CallInstanceOf = new(@"(?<![\w.])(?<fn>[A-Za-z_]\w*(?:\s*\.\s*[A-Za-z_]\w*)*)\s*\(\s*[A-Za-z_]\w*\s*(?<close>\))(?=\s*instanceof\b)", I);

    public static string Source(string apex)
    {
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();

        foreach (Match m in Hours.Matches(masked)) edits.Add((m.Index, m.Length, ""));

        // A local named accessLevel hides the enum in C#.
        if (ShadowedLevel.IsMatch(masked))
            foreach (Match m in Level.Matches(masked)) edits.Add((m.Index, m.Length, "System.AccessLevel"));

        foreach (Match m in ToStringDecl.Matches(masked))
            if (m.Value != "toString") edits.Add((m.Index, m.Length, "toString"));

        // Account.fields.Name is the same token as Account.Name.
        foreach (Match m in FieldToken.Matches(masked))
        {
            var owner = FieldOwner.Match(masked.Substring(Math.Max(0, m.Index - 100), Math.Min(100, m.Index)));
            if (!owner.Success) continue;
            var name = owner.Groups[1].Value;
            if (StandardSchema.IsStandard(name) || name.EndsWith("__c", StringComparison.OrdinalIgnoreCase))
                edits.Add((m.Index, m.Length, ""));
        }

        // A conditional inside an index reads like an inline query to later passes.
        if (masked.Contains('?'))
        {
            foreach (Match m in Index.Matches(masked))
            {
                var close = SourceScanner.FindClose(masked, m.Index);
                if (close < 0) continue;
                var body = masked.Substring(m.Index + 1, close - m.Index - 1);
                if (!TopLevelConditional(body)) continue;
                var after = SourceScanner.NextNonSpace(masked, close + 1);
                if (after < masked.Length && "+-*/=".Contains(masked[after])) continue;
                edits.Add((m.Index, 1, ".get("));
                edits.Add((close, 1, ")"));
            }
        }

        // Later passes read f(name) instanceof T as a cast, so group the call.
        foreach (Match m in CallInstanceOf.Matches(masked))
        {
            var start = m.Index;
            if (m.Groups["fn"].Value.ToLowerInvariant() is "return" or "new") continue;
            var b = SourceScanner.PrevNonSpace(masked, start - 1);
            if (b >= 0 && (SourceScanner.IsIdent(masked[b]) || masked[b] is ')' or ']' or '.' or '>') && !Regex.IsMatch(masked.Substring(Math.Max(0, b - 6), Math.Min(7, b + 1)), @"\breturn$", RegexOptions.IgnoreCase)) continue;
            var end = m.Groups["close"].Index + 1;
            edits.Add((start, 0, "("));
            edits.Add((end, 0, ")"));
        }

        return edits.Count == 0 ? apex : SourceScanner.Apply(apex, edits);
    }

    // Static platform calls keep their name when a user member shares it.
    public static bool IsPlatformCall(string code, int at, string member)
    {
        if (member is not ("now" or "today") || at == 0 || code[at - 1] != '.') return false;
        var s = at - 1;
        while (s > 0 && SourceScanner.IsIdent(code[s - 1])) s--;
        return code.Substring(s, at - 1 - s) is "Datetime" or "Date" or "System";
    }

    private static bool TopLevelConditional(string body)
    {
        var depth = 0;
        var found = false;
        for (var i = 0; i < body.Length; i++)
        {
            var c = body[i];
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (depth == 0 && c == ',') return false;
            else if (depth == 0 && c == '?' && (i + 1 >= body.Length || body[i + 1] is not ('.' or '?'))) found = true;
        }
        return found && body.Contains(':');
    }

    // Conversions Apex performs implicitly that C# rejects.
    public static string Conversion(string from, string to, ExpressionSyntax expr)
    {
        if (to == "Apex.System.List<object>" && from.StartsWith("Apex.System.List<")) return Rt + "ApexCovariance.Up<" + Rt + "List<object>>(";
        if (from == "Apex.System.SObjectType" && to == "Apex.System.DescribeSObjectResult") return Rt + "Wide5CCompat.Describe(";
        // RecordType.SObjectType passed as a field names the SobjectType field.
        if (from == "Apex.System.SObjectType" && to == "Apex.System.SObjectField" && expr is MemberAccessExpressionSyntax f && f.Name.Identifier.ValueText == "SObjectType")
            return Rt + "Wide5CCompat.TypeField(";
        if (from == "object" && expr is InvocationExpressionSyntax call)
        {
            var name = call.Expression switch
            {
                MemberAccessExpressionSyntax a => a.Name.Identifier.ValueText,
                IdentifierNameSyntax n => n.Identifier.ValueText,
                _ => null
            };
            // Database.Batchable.start is typed as object in C#.
            if (name == "start" && to == "Apex.System.Database.QueryLocator") return Rt + "ApexCovariance.Cast<" + Rt + "Database.QueryLocator>(";
            if (name == "Box" && call.Expression.ToString().EndsWith("ApexBoxing.Box"))
                return to switch
                {
                    "Apex.System.ApexInteger" => Rt + "ApexBoxing.ToInteger(",
                    "Apex.System.ApexLong" => Rt + "ApexBoxing.ToLong(",
                    "Apex.System.ApexDecimal" => Rt + "ApexBoxing.ToDecimal(",
                    "Apex.System.ApexDouble" => Rt + "ApexBoxing.ToDouble(",
                    "Apex.System.ApexBoolean" => Rt + "ApexBoxing.ToBoolean(",
                    _ => null
                };
        }
        return null;
    }

    // A user method renamed with _m leaves the runtime method of that name intact.
    public static Microsoft.CodeAnalysis.Text.TextChange? Unrename(SyntaxNode root, Microsoft.CodeAnalysis.Text.TextSpan span)
    {
        var token = root.FindToken(span.Start);
        var text = token.ValueText;
        if (!text.EndsWith("_m") || text.Length < 3 || token.Parent?.Parent is not InvocationExpressionSyntax && token.Parent?.Parent?.Parent is not InvocationExpressionSyntax) return null;
        return new Microsoft.CodeAnalysis.Text.TextChange(new Microsoft.CodeAnalysis.Text.TextSpan(token.Span.End - 2, 2), "");
    }

    public static ConditionalExpressionSyntax AmbiguousConditional(SyntaxNode node)
    {
        var c = node.FirstAncestorOrSelf<ConditionalExpressionSyntax>();
        if (c != null) return c;
        if (node.FirstAncestorOrSelf<AssignmentExpressionSyntax>() is { } a) return a.Right as ConditionalExpressionSyntax;
        if (node.FirstAncestorOrSelf<BinaryExpressionSyntax>() is { } b) return b.Right as ConditionalExpressionSyntax ?? b.Left as ConditionalExpressionSyntax;
        return null;
    }
}
