namespace Apex.System;

public static partial class DataCompatRuntime
{
    // The catalog lists one target for these lookups, which in Salesforce point at many object types.
    public static bool IsOpenLookup(string objectName, string field)
    {
        if (!UserQuery || objectName == null || field == null) return false;
        return (objectName.ToLowerInvariant(), field.ToLowerInvariant()) is
            ("contentdocumentlink", "linkedentityid") or ("attachment" or "note" or "feeditem", "parentid");
    }
}

// String.replaceAll and String.replaceFirst read the replacement with Java rules.
internal static class JavaReplacement
{
    public static string Replace(string value, string pattern, string replacement, int count)
    {
        var regex = new global::System.Text.RegularExpressions.Regex(JavaRegexClasses.Translate(pattern));
        return regex.Replace(value, Convert(replacement ?? string.Empty, regex), count);
    }

    private static string Convert(string text, global::System.Text.RegularExpressions.Regex regex)
    {
        if (text.IndexOfAny(new[] { '\\', '$' }) < 0) return text;
        var groups = regex.GetGroupNumbers().Length - 1;
        var sb = new global::System.Text.StringBuilder(text.Length + 4);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\\' && i + 1 < text.Length)
            {
                var next = text[++i];
                sb.Append(next);
                if (next == '$') sb.Append('$');
            }
            else if (c == '$' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]))
            {
                var index = text[++i] - '0';
                while (i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]) && index * 10 + (text[i + 1] - '0') <= groups)
                    index = index * 10 + (text[++i] - '0');
                sb.Append("${").Append(index).Append('}');
            }
            else if (c == '$' && !(i + 1 < text.Length && text[i + 1] == '{')) sb.Append("$$");
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
