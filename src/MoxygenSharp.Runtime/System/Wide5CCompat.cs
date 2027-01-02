using global::System.Text;
using global::System.Text.RegularExpressions;

namespace Apex.System;

public static class Wide5CCompat
{
    public static DescribeSObjectResult Describe(SObjectType type) => type?.getDescribe();

    public static SObjectField TypeField(SObjectType type) => type?.getDescribe().fields.getMap().get("SobjectType");

    private static readonly Regex FromEnd = new(@"\bFROM\s+[\w.]+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    internal static bool EndsFrom(string text) => FromEnd.IsMatch(text);

    private static readonly Regex Flags = new(@"\G\(\?([idmsuxU]*)(?:-([idmsuxU]+))?([:)])");
    private static readonly Regex Braces = new(@"\G\{\d+(?:,\d*)?\}");

    // Java inline flags u, U and d, and possessive quantifiers.
    internal static string JavaRegex(string pattern)
    {
        if (string.IsNullOrEmpty(pattern)) return pattern;
        if (!pattern.Contains("(?") && !pattern.Contains("++") && !pattern.Contains("*+") && !pattern.Contains("?+") && !pattern.Contains("}+")) return pattern;
        var sb = new StringBuilder(pattern.Length + 8);
        var groups = new Stack<int>();
        var atom = -1;
        var quant = -1;
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];
            if (quant >= 0 && c == '+')
            {
                sb.Insert(atom, "(?>").Append(')');
                quant = -1;
                i++;
                continue;
            }
            if (quant >= 0 && c == '?') { sb.Append(c); quant = -1; i++; continue; }
            quant = -1;
            if (c == '\\' && i + 1 < pattern.Length)
            {
                var n = pattern[i + 1];
                var len = 2;
                if (n == 'Q')
                {
                    var e = pattern.IndexOf(@"\E", i + 2, StringComparison.Ordinal);
                    len = (e < 0 ? pattern.Length : e + 2) - i;
                }
                else if (n is 'p' or 'P' or 'k' && i + 2 < pattern.Length && pattern[i + 2] is '{' or '<')
                {
                    var e = pattern.IndexOf(pattern[i + 2] == '{' ? '}' : '>', i + 3);
                    if (e > 0) len = e - i + 1;
                }
                else if (n == 'u') len = global::System.Math.Min(6, pattern.Length - i);
                else if (n == 'x') len = global::System.Math.Min(4, pattern.Length - i);
                else if (n == 'c') len = global::System.Math.Min(3, pattern.Length - i);
                else if (char.IsAsciiDigit(n)) while (i + len < pattern.Length && char.IsAsciiDigit(pattern[i + len])) len++;
                atom = sb.Length;
                sb.Append(pattern, i, len);
                if (n == 'Q') atom = -1;
                i += len;
                continue;
            }
            if (c == '[')
            {
                var j = i + 1;
                if (j < pattern.Length && pattern[j] == '^') j++;
                if (j < pattern.Length && pattern[j] == ']') j++;
                while (j < pattern.Length && pattern[j] != ']') j += pattern[j] == '\\' ? 2 : 1;
                j = global::System.Math.Min(j + 1, pattern.Length);
                atom = sb.Length;
                sb.Append(pattern, i, j - i);
                i = j;
                continue;
            }
            if (c == '(')
            {
                groups.Push(sb.Length);
                atom = -1;
                var f = Flags.Match(pattern, i);
                if (f.Success && (f.Groups[1].Length + f.Groups[2].Length) > 0)
                {
                    static string Keep(string s) => new(s.Where(ch => ch is not ('u' or 'U' or 'd')).ToArray());
                    var on = Keep(f.Groups[1].Value);
                    var off = Keep(f.Groups[2].Value);
                    var set = on + (off.Length > 0 ? "-" + off : "");
                    if (f.Groups[3].Value == ":") sb.Append("(?").Append(set).Append(':');
                    else
                    {
                        groups.Pop();
                        if (set.Length > 0) sb.Append("(?").Append(set).Append(')');
                    }
                    i += f.Length;
                    continue;
                }
                sb.Append(c);
                i++;
                if (i < pattern.Length && pattern[i] == '?')
                {
                    sb.Append('?');
                    i++;
                    if (i < pattern.Length && pattern[i] is ':' or '=' or '!' or '>') sb.Append(pattern[i++]);
                }
                continue;
            }
            if (c == ')')
            {
                atom = groups.Count > 0 ? groups.Pop() : -1;
                sb.Append(c);
                i++;
                continue;
            }
            if (atom >= 0)
            {
                var len = c is '*' or '+' or '?' ? 1 : c == '{' && Braces.Match(pattern, i) is { Success: true } b ? b.Length : 0;
                if (len > 0)
                {
                    quant = sb.Length;
                    sb.Append(pattern, i, len);
                    i += len;
                    continue;
                }
            }
            atom = c is '|' or '^' or '$' ? -1 : sb.Length;
            sb.Append(c);
            i++;
        }
        return sb.ToString();
    }
}

public partial class Messaging
{
    public static List<SendEmailResult> sendEmailMessage(List<ID> emailMessageIds) => sendEmailMessage(emailMessageIds, true);

    public static List<SendEmailResult> sendEmailMessage(List<ID> emailMessageIds, bool allOrNothing)
    {
        if (emailMessageIds == null) throw new IllegalArgumentException("null is not a valid list.");
        var messages = new List<SingleEmailMessage>();
        var missing = new global::System.Collections.Generic.List<SendEmailResult>();
        foreach (var id in emailMessageIds)
        {
            var record = LoadRecord(id);
            if (record == null)
            {
                var failure = MassEmailFailure("INVALID_CROSS_REFERENCE_KEY", "SendEmail failed. First exception on row " + missing.Count + "; first error: INVALID_CROSS_REFERENCE_KEY, invalid cross reference id: []");
                if (allOrNothing) throw new EmailException(FirstErrorMessage(failure));
                missing.Add(failure);
                continue;
            }
            var message = new SingleEmailMessage();
            message.setSubject(FieldText(record, "Subject"));
            message.setPlainTextBody(FieldText(record, "TextBody"));
            message.setHtmlBody(FieldText(record, "HtmlBody"));
            message.setToAddresses(DraftAddresses(FieldText(record, "ToAddress")));
            message.setCcAddresses(DraftAddresses(FieldText(record, "CcAddress")));
            message.setBccAddresses(DraftAddresses(FieldText(record, "BccAddress")));
            message.setSaveAsActivity(false);
            messages.add(message);
            missing.Add(null);
        }
        var sent = sendEmail(messages, allOrNothing);
        var results = new List<SendEmailResult>();
        var next = 0;
        foreach (var failure in missing) results.add(failure ?? sent.get(next++));
        return results;
    }

    private static string[] DraftAddresses(string text) =>
        (text ?? "").Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public static partial class Limits
{
    internal static T AsOneDml<T>(Func<T> work)
    {
        var (statements, rows) = (dmlStatements, dmlRows);
        try { return work(); }
        finally
        {
            if (dmlStatements > statements)
            {
                (dmlStatements, dmlRows) = (statements, rows);
                recordDml(1);
            }
        }
    }
}

public partial class Database
{
    // A failed partial update still reports the record's Id.
    private static List<T> KeepFailedIds<T>(List<SObject> records, List<T> results) where T : SaveResult
    {
        if (records == null || results == null || records.Count != results.Count) return results;
        for (var i = 0; i < results.Count; i++)
            if (results[i] is { success: false } r && string.IsNullOrEmpty(r.id) && records[i]?.Id is { } id && r.errors?.FirstOrDefault()?.statusCode != StatusCode.INVALID_CROSS_REFERENCE_KEY && !Wide17DNoId(records[i], r)) r.id = id.ToString();
        return results;
    }
}
