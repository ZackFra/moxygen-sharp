using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

// Transpiler support for SOQL datetime constants, SOSL indexing, and hooks
// that let the Moxygen engine follow Salesforce semantics for user queries.
internal static class SoqlCompatSupport
{
    private const string Marker = "MXCOLON";
    private const RegexOptions I = RegexOptions.IgnoreCase | RegexOptions.Compiled;
    private static readonly Regex QueryStart = new(@"\G\[\s*(select|find)\b", I);
    private static readonly Regex TimeConst = new(@"(?<![\w.:])(?:\d{4}-\d{2}-\d{2}[Tt])?\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:[Zz]|[+-]\d{2}:?\d{2})?", RegexOptions.Compiled);
    private static readonly Regex FindCall = new(@"\bSosl\.find\(", RegexOptions.Compiled);
    private static readonly Regex TypedTarget = new(@"\bList<(?<t>[A-Za-z_]\w*)>\s+@?\w+\s*(?:=|\bin)\s*$", RegexOptions.Compiled);

    public static string Convert(string apex, string ns, Func<string, string> transpile)
    {
        if (apex == null) return transpile(apex);
        if (ns == "Moxygen")
        {
            var engine = transpile(Wide9CCompat.Engine(Hook(apex)));
            return apex.Contains("class RecordOrderByHandler ") ? engine.Replace("sObjects.sort(comparator);", "global::MoxygenSharp.Moxygen.OrderBySort.Run(sObjects, comparator);") : engine;
        }
        var prepared = Preprocess(apex);
        var code = transpile(prepared);
        if (prepared.Contains(Marker)) code = code.Replace(Marker, ":");
        return code.Contains("Sosl.find(") ? RewriteFind(code) : code;
    }

    private static string Hook(string apex)
    {
        if (apex.Contains("class Common {"))
        {
            apex = Regex.Replace(apex, @"return \(Map<String, Object>\) JSON\.deserializeUntyped\(\s*JSON\.serialize\(record\)\s*\);", "return JSON.RoundTripMap(record);");
            apex = Regex.Replace(apex, @"return \(SObject\) JSON\.deserialize\(\s*JSON\.serialize\(recordMap\),\s*Type\.forName\(sObjectType\)\s*\);", "return JSON.RoundTripRecord(recordMap, sObjectType);");
        }
        else if (apex.Contains("class FieldSelectHandler "))
            apex = Regex.Replace(apex, @"Map<String, Object> objMap = Common\.mapFromRecord\(queriedRecord\);.*?recordFromMap\(objMap, SObjectName\);", "queriedRecord = JSON.RoundTripPut(queriedRecord, fieldName, fieldValue, sObjectName);", RegexOptions.Singleline);
        else if (apex.Contains("class MockRecordQueryHandler "))
            apex = apex.Replace("return queriedrecord;", "return JSON.ReleaseRoundTrip(queriedRecord);");
        if (apex.Contains("class WhereLogicHandler "))
            apex = apex.Replace("fieldValue = adjustForSoqlDateString(fieldValue, fieldType);",
                "if (!(SoqlCompat.Active && SoqlCompat.IsId(sObjectFieldValue) && fieldValue != null && (handler instanceof GreaterThanHandler || handler instanceof GreaterThanOrEqualHandler || handler instanceof LessThanHandler || handler instanceof LessThanOrEqualHandler))) { fieldValue = adjustForSoqlDateString(fieldValue, fieldType); }");
        if (apex.Contains("class LikeHandler"))
            apex = apex.Replace("if (sObjectFieldValue == null) {", "if (fieldValue == null && SoqlCompat.Active) { return sObjectFieldValue == null; }\n        if (sObjectFieldValue == null) {");
        if (apex.Contains("class ParentSubQuerySelectHandler"))
            apex = apex.Replace("Map<Id, sObject> mockRecords = DataStore.getAllBySot(", "DataCompatRuntime.LoadParent(parentRecord.Id);\n            Map<Id, sObject> mockRecords = DataStore.getAllBySot(");
        if (apex.Contains("class WhereLogicParentFieldStrategy"))
        {
            apex = apex.Replace("SObject parentRecord = record;",
                "SObject missingParent = SoqlCompat.MissingParent(record, fieldNode.id);\n        if (missingParent != null) { return new WhereLogicComparisonResults.Builder().setRecordFieldValue(null).setFinalField(fieldNode.id.substringAfterLast('.')).setIsPolymorphicTypeField(false).setParentRecord(missingParent).build(); }\n        SObject parentRecord = record;");
        }
        else if (apex.Contains("class SObjectComparator"))
        {
            apex = apex.Replace("if (relationshipName != null && relationshipName.contains('.')) {",
                "if (SoqlCompat.Active && relationshipName != null && relationshipName.contains('.')) { fieldValue = SoqlCompat.Read(storedRecord(sObj), relationshipName); } else if (relationshipName != null && relationshipName.contains('.')) {");
        }
        else if (apex.Contains("class LimitParser"))
        {
            apex = apex.Replace("if (subquery.length() != 0) {", "if (subquery.length() != 0 && !(SoqlCompat.Active && subquery.startsWith(')'))) {");
        }
        else if (apex.Contains("class LikeHandler"))
        {
            apex = apex.Replace("String regexPattern =", "if (SoqlCompat.Active) { return SoqlCompat.Like(sObjectFieldValue, fieldValue); }\n        String regexPattern =");
        }
        else if (System.Text.RegularExpressions.Regex.Match(apex, @"class (Greater|Less)Than(OrEqual)?Handler ") is { Success: true } cmp)
        {
            var op = (cmp.Groups[1].Value == "Greater" ? ">" : "<") + (cmp.Groups[2].Success ? "=" : "");
            apex = apex.Replace("throw new QueryException('Invalid field type');",
                $"if (SoqlCompat.Active && SoqlCompat.IsId(sObjectFieldValue)) {{ return SoqlCompat.CompareIds(sObjectFieldValue, fieldValue) {op} 0; }}\n            throw new QueryException('Invalid field type');");
        }
        return apex;
    }

    private static string Preprocess(string apex)
    {
        if (apex.IndexOf('[') < 0) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var sb = new StringBuilder(apex.Length);
        var i = 0;
        while (i < apex.Length)
        {
            var open = masked.IndexOf('[', i);
            if (open < 0) break;
            sb.Append(apex, i, open - i);
            i = open;
            var start = QueryStart.Match(masked, open);
            var close = start.Success ? SourceScanner.FindClose(masked, open) : -1;
            if (close < 0) { sb.Append('['); i++; continue; }

            var query = apex.Substring(open, close - open + 1);
            var inner = masked.Substring(open, close - open + 1);
            // The upstream splitter reads every colon as a bind.
            query = SourceScanner.Apply(query, TimeConst.Matches(inner).Select(m => (m.Index, m.Length, m.Value.Replace(":", Marker)))
                .Concat(Regex.Matches(inner, @"(?i)(?<=\b(?:in|like|includes|excludes|limit|offset)):(?=\s*[A-Za-z_])").Select(m => (m.Index, 0, " "))).ToList());
            sb.Append(query);
            i = close + 1;
            if (!start.Groups[1].Value.Equals("find", StringComparison.OrdinalIgnoreCase)) continue;
            for (var next = SourceScanner.NextNonSpace(masked, i); next < masked.Length && masked[next] == '['; next = SourceScanner.NextNonSpace(masked, i))
            {
                var end = SourceScanner.FindClose(masked, next);
                if (end < 0) break;
                sb.Append(".get(").Append(apex, next + 1, end - next - 1).Append(')');
                i = end + 1;
            }
        }
        return sb.Append(apex, i, apex.Length - i).ToString();
    }

    // `List<Account> rows = [FIND ...][0];`
    private static string RewriteFind(string code)
    {
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in FindCall.Matches(masked))
        {
            var close = SourceScanner.FindClose(masked, m.Index + m.Length - 1);
            if (close < 0) continue;
            var get = Regex.Match(masked.Substring(close + 1), @"^\s*\.get\(");
            if (!get.Success) continue;
            var end = SourceScanner.FindClose(masked, close + get.Length);
            if (end < 0) continue;
            var from = masked.LastIndexOfAny(new[] { ';', '{', '}' }, Math.Max(m.Index - 1, 0)) + 1;
            var target = TypedTarget.Match(masked.Substring(from, m.Index - from));
            if (!target.Success || target.Groups["t"].Value == "SObject") continue;
            edits.Add((m.Index, 0, $"((List<{target.Groups["t"].Value}>)"));
            edits.Add((end + 1, 0, ")"));
        }
        return SourceScanner.Apply(code, edits);
    }
}
