using System.Text;
using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class StatusCode
{
    public const string DUPLICATE_SENDER_DISPLAY_NAME = "DUPLICATE_SENDER_DISPLAY_NAME";
}

public partial class Messaging
{
    private static bool Wide24DFlag(bool? value, string property) => value ?? throw new NullPointerException("Cannot set property " + property + " to NULL");

    public static void reserveSingleEmailCapacity(int? amountReserved) => reserveSingleEmailCapacity(amountReserved ?? throw new NullPointerException("Argument 1 cannot be null"));
    public static void reserveMassEmailCapacity(int? amountReserved) => reserveMassEmailCapacity(amountReserved ?? throw new NullPointerException("Argument 1 cannot be null"));

    public abstract partial class Email
    {
        public void setBccSender(ApexBoolean value) => setBccSender(Wide24DFlag(value, "bccSender"));
        public void setSaveAsActivity(ApexBoolean value) => setSaveAsActivity(Wide24DFlag(value, "saveAsActivity"));
        public void setUseSignature(ApexBoolean value) => setUseSignature(Wide24DFlag(value, "useSignature"));
    }

    public partial class SingleEmailMessage
    {
        public void setTreatBodiesAsTemplate(ApexBoolean value) => setTreatBodiesAsTemplate(Wide24DFlag(value, "treatBodiesAsTemplate"));
        public void setTreatTargetObjectAsRecipient(ApexBoolean value) => setTreatTargetObjectAsRecipient(Wide24DFlag(value, "treatTargetObjectAsRecipient"));
    }

    public partial class EmailFileAttachment
    {
        public void setInline(ApexBoolean value) => setInline(Wide24DFlag(value, "inline"));
    }

    private static SendEmailResult Wide24DSender(SingleEmailMessage m) =>
        m.getOrgWideEmailAddressId() != null && m.getSenderDisplayName() is { } name
            ? Failure(StatusCode.DUPLICATE_SENDER_DISPLAY_NAME, "When an org-wide Email Address ID is specified, a sender display name may not be specified.", "senderDisplayName", name)
            : null;

    private static SendEmailResult Wide24DMass(MassEmailMessage m)
    {
        var ids = m.getTargetObjectIds();
        if (ids.Count == 0) return Failure("REQUIRED_FIELD_MISSING", "Missing target object ids (contact, lead or user)");
        return m.getSaveAsActivity() && ids.Any(i => Convert.ToString(i)?.StartsWith("005", StringComparison.Ordinal) == true)
            ? Failure("INVALID_SAVE_AS_ACTIVITY_FLAG", "saveAsActivity must be false when sending mail to users.")
            : null;
    }

    // Classic merge fields print the 15-character form of an Id.
    private static string Wide24DMerged(object value, string field)
    {
        var text = FormatMergeValue(value);
        return text.Length == 18 && (value is ID || field.EndsWith(".Id", StringComparison.OrdinalIgnoreCase) || field.Equals("Id", StringComparison.OrdinalIgnoreCase)) ? text[..15] : text;
    }

    public static InboundEmail extractInboundEmail(Blob rawData, bool includeForwardedAttachments) =>
        Wide24DExtract(Encoding.Latin1.GetString((rawData ?? throw new NullPointerException("Argument 1 cannot be null")).bytes()));

    public static InboundEmail extractInboundEmail(string rawData, bool includeForwardedAttachments) =>
        extractInboundEmail(Blob.valueOf(rawData ?? throw new NullPointerException("Argument 1 cannot be null")), includeForwardedAttachments);

    private static (List<InboundEmail.Header> Headers, string Body) Wide24DSplit(string raw)
    {
        var headers = new List<InboundEmail.Header>();
        var at = 0;
        while (at < raw.Length)
        {
            var end = raw.IndexOf('\n', at);
            var line = (end < 0 ? raw[at..] : raw[at..end]).TrimEnd('\r');
            at = end < 0 ? raw.Length : end + 1;
            if (line.Length == 0) break;
            if (line[0] is ' ' or '\t' && headers.Count > 0) { headers[headers.Count - 1].value += " " + line.Trim(); continue; }
            var colon = line.IndexOf(':');
            if (colon > 0) headers.add(new InboundEmail.Header { name = line[..colon].Trim(), value = line[(colon + 1)..].Trim() });
        }
        return (headers, raw[at..]);
    }

    private static string Wide24DHeader(List<InboundEmail.Header> headers, string name) =>
        headers.FirstOrDefault(h => string.Equals(h.name, name, StringComparison.OrdinalIgnoreCase))?.value;

    private static Encoding Wide24DCharset(string name)
    {
        if (string.IsNullOrEmpty(name)) return Encoding.UTF8;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try { return Encoding.GetEncoding(name); }
        catch (global::System.Exception e) when (e is ArgumentException or NotSupportedException) { return Encoding.UTF8; }
    }

    private static byte[] Wide24DBase64(string text)
    {
        var clean = Regex.Replace(text, @"[^A-Za-z0-9+/]", "");
        clean = clean[..(clean.Length - (clean.Length % 4 == 1 ? 1 : 0))];
        return Convert.FromBase64String(clean.PadRight((clean.Length + 3) / 4 * 4, '='));
    }

    private static byte[] Wide24DQuoted(string text)
    {
        text = Regex.Replace(text, @"=\r?\n", "");
        var bytes = new global::System.Collections.Generic.List<byte>();
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '=' && i + 2 < text.Length && Uri.IsHexDigit(text[i + 1]) && Uri.IsHexDigit(text[i + 2]))
            {
                bytes.Add(Convert.ToByte(text.Substring(i + 1, 2), 16));
                i += 2;
            }
            else bytes.Add((byte)text[i]);
        }
        return bytes.ToArray();
    }

    private static string Wide24DWords(string value)
    {
        if (value == null) return null;
        value = Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(value));
        value = Regex.Replace(value, @"(\?=)\s+(=\?)", "$1$2");
        return Regex.Replace(value, @"=\?([^?]+)\?([bBqQ])\?([^?]*)\?=", m => Wide24DCharset(m.Groups[1].Value).GetString(
            m.Groups[2].Value is "b" or "B" ? Wide24DBase64(m.Groups[3].Value) : Wide24DQuoted(m.Groups[3].Value.Replace('_', ' '))));
    }

    private static global::System.Collections.Generic.List<(string Name, string Address)> Wide24DAddresses(string value)
    {
        var found = new global::System.Collections.Generic.List<(string, string)>();
        if (string.IsNullOrWhiteSpace(value)) return found;
        foreach (var part in Regex.Split(value, @",(?=(?:[^""]*""[^""]*"")*[^""]*$)"))
        {
            var text = part.Trim();
            if (text.Length == 0) continue;
            var m = Regex.Match(text, @"^(.*?)\s*<([^>]*)>");
            if (!m.Success) { found.Add((null, text)); continue; }
            var name = Wide24DWords(m.Groups[1].Value.Trim().Trim('"'));
            found.Add((name.Length == 0 ? null : name, m.Groups[2].Value.Trim()));
        }
        return found;
    }

    private static List<string> Wide24DAddressList(string value) =>
        Wide24DAddresses(value) is { Count: > 0 } all ? new List<string>(all.Select(a => a.Address)) : null;

    private static string Wide24DParam(string header, string name)
    {
        if (header == null) return null;
        var m = Regex.Match(header, @";\s*" + name + @"\s*=\s*(?:""([^""]*)""|([^;\s]*))", RegexOptions.IgnoreCase);
        return !m.Success ? null : m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
    }

    private static InboundEmail Wide24DExtract(string raw)
    {
        var (headers, body) = Wide24DSplit(raw);
        var mail = new InboundEmail { headers = headers };
        if (Wide24DAddresses(Wide24DHeader(headers, "From")).FirstOrDefault() is { Address: not null } from)
            (mail.fromName, mail.fromAddress) = from;
        mail.toAddresses = Wide24DAddressList(Wide24DHeader(headers, "To"));
        mail.ccAddresses = Wide24DAddressList(Wide24DHeader(headers, "Cc"));
        mail.replyTo = Wide24DAddresses(Wide24DHeader(headers, "Reply-To")).FirstOrDefault().Address ?? mail.fromAddress;
        mail.subject = Wide24DWords(Wide24DHeader(headers, "Subject"));
        mail.messageId = Wide24DHeader(headers, "Message-ID");
        mail.inReplyTo = Wide24DHeader(headers, "In-Reply-To");
        var references = (Wide24DHeader(headers, "References") ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (mail.inReplyTo != null) references.Add(mail.inReplyTo);
        if (references.Count > 0) mail.references = new List<string>(references);
        Wide24DPart(mail, headers, body, 0);
        return mail;
    }

    private static void Wide24DPart(InboundEmail mail, List<InboundEmail.Header> headers, string body, int depth)
    {
        var contentType = Wide24DHeader(headers, "Content-Type");
        var type = contentType?.Split(';')[0].Trim().ToLowerInvariant() ?? "text/plain";
        if (type.StartsWith("multipart/") && depth < 20 && Wide24DParam(contentType, "boundary") is { Length: > 0 } boundary)
        {
            var parts = Regex.Split(body, @"(?:^|\r?\n)--" + Regex.Escape(boundary));
            for (var i = 1; i < parts.Length; i++)
            {
                if (parts[i].StartsWith("--")) break;
                var line = parts[i].IndexOf('\n');
                var (inner, content) = Wide24DSplit(line < 0 ? "" : parts[i][(line + 1)..]);
                Wide24DPart(mail, inner, content, depth + 1);
            }
            return;
        }

        var bytes = (Wide24DHeader(headers, "Content-Transfer-Encoding") ?? "").ToLowerInvariant() switch
        {
            "base64" => Wide24DBase64(body),
            "quoted-printable" => Wide24DQuoted(body),
            _ => Encoding.Latin1.GetBytes(body),
        };
        var disposition = Wide24DHeader(headers, "Content-Disposition");
        var file = Wide24DWords(Wide24DParam(disposition, "filename") ?? Wide24DParam(contentType, "name"));
        var charset = Wide24DParam(contentType, "charset");
        var attached = file != null || disposition?.StartsWith("attachment", StringComparison.OrdinalIgnoreCase) == true;
        if (type.StartsWith("text/"))
        {
            var text = Wide24DCharset(charset).GetString(bytes);
            if (!attached && type == "text/plain" && mail.plainTextBody == null) mail.plainTextBody = text;
            else if (!attached && type == "text/html" && mail.htmlBody == null) mail.htmlBody = text;
            else (mail.textAttachments ??= new()).add(new InboundEmail.TextAttachment { body = text, charset = charset ?? "UTF-8", fileName = file, headers = headers, mimeTypeSubType = type });
        }
        else (mail.binaryAttachments ??= new()).add(new InboundEmail.BinaryAttachment { body = new Blob(bytes), fileName = file, headers = headers, mimeTypeSubType = type });
    }
}
