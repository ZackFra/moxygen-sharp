using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class ConfigCompatSupport
{
    private static readonly Regex Upsert = new(@"(?<=^|[;{}):]|\belse|\bdo)\s*upsert\s+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Keyed = new(@"__moxygenUpsert_(\w+)__\s*\(\s*\)\s*;\s*Soql\.(upsert(?:AsUser|AsSystem)?)\(", RegexOptions.Compiled);
    private static readonly Regex Key = new(@"^[A-Za-z_]\w*(?:\s*\.\s*[A-Za-z_]\w*)*$", RegexOptions.Compiled);
    private static readonly Regex Recalc = new(@"(?<![\w.])(?:System\s*\.\s*)?Formula\s*\.\s*recalculateFormulas\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Preprocess(string apex, string ns)
    {
        if (apex == null) return apex;
        if (ns == "Moxygen") return PatchEngine(apex);
        if (apex.Contains("recalculateFormulas", StringComparison.OrdinalIgnoreCase))
        {
            var masked = SourceScanner.Mask(apex, false);
            apex = SourceScanner.Apply(apex, Recalc.Matches(masked).Select(m => (m.Index, m.Length, "Formula.recalculateFormulas")).ToList());
        }

        return apex.Contains("upsert", StringComparison.OrdinalIgnoreCase) ? RewriteUpsert(apex) : apex;
    }

    private static string PatchEngine(string apex)
    {
        apex = Wide7BCompat.PatchEngine(apex);
        if (apex.Contains("class IncludesHandler"))
        {
            return apex.Replace("values.add(((Node) obj).id.toLowerCase() + ';');", "values.add(((Node) obj).id);")
                .Replace("String fieldString = ((String) sObjectFieldValue).toLowerCase();",
                    "if (values != null) { return ConfigCompat.Includes(sObjectFieldValue, values); }\n        String fieldString = ((String) sObjectFieldValue).toLowerCase();");
        }

        if (apex.Contains("class WhereLogicHandler"))
        {
            return apex.Replace("            fieldValue = adjustForSoqlDateString(fieldValue, fieldType);\n        }\n",
                "            fieldValue = adjustForSoqlDateString(fieldValue, fieldType);\n        }\n" +
                "        if (fieldType == Schema.DisplayType.MULTIPICKLIST && (operatorId == Token.XEQUALS || operatorId == Token.XNOT_EQUALS || operatorId == Token.XALT_NOT_EQUALS)) {\n" +
                "            return handler.handle(Wide6ACompat.MultiKey(sObjectFieldValue), Wide6ACompat.MultiKey(fieldValue));\n        }\n");
        }

        if (apex.Contains("class WhereLogicParentFieldStrategy"))
            return apex.Replace("if (finalFieldApiName == 'Type') {", "if (finalFieldApiName == 'Type' && isPolymorphic) {");

        if (apex.Contains("class SObjectComparator"))
        {
            return apex.Replace("        return fieldValue;\n    }", "        return ConfigCompat.SortKey(sObj, relationshipName != null ? relationshipName : fieldApiName, fieldValue);\n    }");
        }

        if (apex.Contains("class MockUpsertHandler"))
        {
            // Keep the merged stored row so fields left out of the upsert survive.
            return apex.Replace("recordToUpdate = setSystemFieldsOnUpdate(recordToUpdate);",
                "recordToUpdate = setSystemFieldsOnUpdate(mockRecords.get(recordToUpdate.Id));");
        }

        return apex;
    }

    // upsert <expression> <key>; for expressions other than a bare identifier.
    private static string RewriteUpsert(string apex)
    {
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Upsert.Matches(masked))
        {
            var start = m.Index + m.Length;
            var end = start;
            while (end < masked.Length && masked[end] != ';')
            {
                if (masked[end] is '(' or '[' or '{')
                {
                    end = SourceScanner.FindClose(masked, end);
                    if (end < 0) break;
                }

                end++;
            }

            if (end < 0 || end >= masked.Length) continue;
            var last = SourceScanner.PrevNonSpace(masked, end - 1);
            var keyStart = last;
            while (keyStart >= start && (SourceScanner.IsIdent(masked[keyStart]) || masked[keyStart] == '.')) keyStart--;
            if (keyStart < start || keyStart == last) continue;
            var key = masked.Substring(keyStart + 1, last - keyStart);
            var exprEnd = SourceScanner.PrevNonSpace(masked, keyStart);
            if (exprEnd < start || !Key.IsMatch(key)) continue;
            var tail = masked[exprEnd];
            if (tail is not (')' or ']' or '}') && !(SourceScanner.IsIdent(tail) && char.IsWhiteSpace(masked[keyStart]))) continue;
            var expr = apex.Substring(start, exprEnd - start + 1).Trim();
            if (Regex.IsMatch(expr, @"^\w+$") || Regex.IsMatch(expr, @"^(as\s+(user|system)|new)$", RegexOptions.IgnoreCase)) continue;
            var field = key.Substring(key.LastIndexOf('.') + 1);
            var kw = m.Index + m.Length - m.Value.TrimStart().Length;
            edits.Add((kw, end + 1 - kw, "{ __moxygenUpsert_" + field + "__(); upsert " + expr + "; }"));
        }

        return SourceScanner.Apply(apex, edits);
    }

    public static string Postprocess(string code)
    {
        if (code == null || !code.Contains("__moxygenUpsert_", StringComparison.Ordinal)) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Keyed.Matches(masked))
        {
            var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
            if (close < 0) continue;
            edits.Add((m.Index, m.Length, "Soql." + m.Groups[2].Value + "("));
            edits.Add((close, 0, ", \"" + m.Groups[1].Value + "\""));
        }

        return SourceScanner.Apply(code, edits);
    }
}
