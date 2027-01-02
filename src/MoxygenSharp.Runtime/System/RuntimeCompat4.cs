using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Apex.System;

// Java predefined character classes, which the .NET engine does not know.
internal static partial class JavaRegexClasses
{
    private static readonly Dictionary<string, string> Classes = new(StringComparer.Ordinal)
    {
        ["Lower"] = "a-z",
        ["Upper"] = "A-Z",
        ["ASCII"] = @"\x00-\x7F",
        ["Alpha"] = "a-zA-Z",
        ["Digit"] = "0-9",
        ["Alnum"] = "a-zA-Z0-9",
        ["Punct"] = @"!-/:-@\[-`{-~",
        ["Graph"] = "!-~",
        ["Print"] = " -~",
        ["Blank"] = @" \t",
        ["Cntrl"] = @"\x00-\x1F\x7F",
        ["XDigit"] = "0-9a-fA-F",
        ["Space"] = @" \t\n\x0B\f\r",
        ["javaLowerCase"] = @"\p{Ll}",
        ["javaUpperCase"] = @"\p{Lu}",
        ["javaWhitespace"] = @"\s",
        ["IsAlphabetic"] = @"\p{L}\p{Nl}",
        ["IsAlpha"] = @"\p{L}\p{Nl}",
        ["IsLetter"] = @"\p{L}",
        ["IsDigit"] = @"\p{Nd}",
        ["IsLowercase"] = @"\p{Ll}",
        ["IsUppercase"] = @"\p{Lu}",
        ["IsWhite_Space"] = @"\s",
    };

    public static string Translate(string pattern)
    {
        pattern = TranslateCodePoints(OrgCCompat.Unquote(pattern));
        if (pattern == null || (!pattern.Contains(@"\p{") && !pattern.Contains(@"\P{"))) return pattern;
        var sb = new StringBuilder(pattern.Length + 16);
        var depth = 0;
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (c == '\\' && i + 1 < pattern.Length)
            {
                var n = pattern[i + 1];
                if (n is 'p' or 'P' && i + 2 < pattern.Length && pattern[i + 2] == '{')
                {
                    var end = pattern.IndexOf('}', i + 3);
                    if (end > 0 && Classes.TryGetValue(pattern.Substring(i + 3, end - i - 3), out var body))
                    {
                        if (depth == 0) sb.Append(n == 'p' ? "[" : "[^").Append(body).Append(']');
                        else if (n == 'p') sb.Append(body);
                        else if (body.StartsWith(@"\p{") && body.IndexOf('\\', 1) < 0) sb.Append(@"\P").Append(body, 2, body.Length - 2);
                        else sb.Append(pattern, i, end - i + 1);
                        i = end;
                        continue;
                    }
                }
                sb.Append(c).Append(n);
                i++;
                continue;
            }
            if (c == '[') depth++;
            else if (c == ']' && depth > 0) depth--;
            sb.Append(c);
        }
        return sb.ToString();
    }
}

// The platform parser reads the first JSON value and ignores whatever follows it.
internal static class JsonLeadingValue
{
    private static readonly Regex Number = new(@"\G-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?", RegexOptions.Compiled);

    public static bool TryRead(string json, out string leading)
    {
        leading = null;
        if (string.IsNullOrWhiteSpace(json)) return false;
        var start = 0;
        while (start < json.Length && char.IsWhiteSpace(json[start])) start++;
        var c = json[start];
        int end;
        if (c is '{' or '[' or '"') end = End(json, start);
        else if (c == '-' || char.IsAsciiDigit(c))
        {
            var m = Number.Match(json, start);
            end = m.Success ? m.Index + m.Length : -1;
            // A leading zero is invalid JSON.
            if (end > 0 && end < json.Length && char.IsAsciiDigit(json[end])) end = -1;
        }
        else
        {
            var word = new[] { "true", "false", "null" }.FirstOrDefault(w => string.CompareOrdinal(json, start, w, 0, w.Length) == 0);
            end = word == null ? -1 : start + word.Length;
            if (end > 0 && end < json.Length && (char.IsLetterOrDigit(json[end]) || json[end] == '_')) end = -1;
        }
        if (end < 0 || string.IsNullOrWhiteSpace(json.Substring(end))) return false;
        var text = json.Substring(start, end - start);
        try { using var _ = JsonDocument.Parse(text); }
        catch (JsonException) { return false; }
        leading = text;
        return true;
    }

    private static int End(string json, int start)
    {
        var depth = 0;
        var inString = false;
        for (var i = start; i < json.Length; i++)
        {
            var c = json[i];
            if (inString)
            {
                if (c == '\\') i++;
                else if (c == '"')
                {
                    inString = false;
                    if (depth == 0) return i + 1;
                }
            }
            else if (c == '"') inString = true;
            else if (c is '{' or '[') depth++;
            else if (c is '}' or ']' && --depth == 0) return i + 1;
        }
        return -1;
    }
}

public static partial class DataCompatRuntime
{
    // Setup rows such as the running user are loaded on demand.
    public static void LoadParent(ID id)
    {
        if (UserQuery && id != null) Stored(id);
    }

    private static decimal? Amount(object value) =>
        value == null ? null : Convert.ToDecimal(ApexBoxing.Unbox(value), global::System.Globalization.CultureInfo.InvariantCulture);

    // Line items keep TotalPrice and UnitPrice consistent with Quantity.
    private static void DeriveLinePrices(SObject record, SObject stored, bool updating)
    {
        DeriveListPrice(stored);
        var quantity = Amount(stored.GetStoredField("Quantity"));
        if (quantity == null) return;
        var unit = Amount(stored.GetStoredField("UnitPrice"));
        var total = Amount(stored.GetStoredField("TotalPrice"));
        var discount = 1m - (Amount(stored.GetStoredField("Discount")) ?? 0m) / 100m;
        var scale = quantity.Value * discount;
        var unitGiven = record.GetStoredField("UnitPrice") != null;
        var totalGiven = record.GetStoredField("TotalPrice") != null;
        if (updating && !unitGiven && !totalGiven && !record.isSet("Quantity") && !record.isSet("Discount")) return;
        if (unit != null && (total == null || (updating && !totalGiven && (unitGiven || Wide9ACompat.KeepsUnitPrice(stored)))))
            stored.put("TotalPrice", unit.Value * scale);
        else if (total != null && scale != 0m && (unit == null || (updating && !unitGiven)))
            stored.put("UnitPrice", global::System.Math.Round(total.Value / scale, 8));
    }
}

public partial class List<T>
{
    // Apex lists only remove by index; remove(T) would otherwise capture boxed indexes.
    public T RemoveAtIndex(int index) => remove(index);
}

public partial class SObject
{
    // Saved text fields hold null where Apex assigned a blank string.
    internal void NullBlankFields()
    {
        List<string> blank = null;
        foreach (var pair in fields)
            if (pair.Value is string text && string.IsNullOrWhiteSpace(text)) (blank ??= new()).Add(pair.Key);
        if (blank != null) foreach (var key in blank) fields[key] = null;
    }
}
