namespace Apex.System;

public partial class Messaging
{
    public static List<SendEmailResult> sendEmail(Email[] messages) => sendEmail(messages, true);

    public static List<SendEmailResult> sendEmail(List<Email> messages) => sendEmail(messages, true);

    public static List<SendEmailResult> sendEmail(Email[] messages, bool allOrNothing) =>
        sendEmail(messages == null ? null : new List<Email>(messages), allOrNothing);

    public static List<SendEmailResult> sendEmail(List<Email> messages, bool allOrNothing)
    {
        var all = messages ?? throw new IllegalArgumentException("null is not a valid list.");
        var mass = new List<MassEmailMessage>(all.OfType<MassEmailMessage>());
        var single = new List<SingleEmailMessage>(all.Where(m => m is not MassEmailMessage).Select(m => (SingleEmailMessage)m));
        if (mass.Count == 0) return sendEmail(single, allOrNothing);
        if (single.Count == 0) return sendEmail(mass, allOrNothing);
        NoNulls(all);
        var singleResults = sendEmail(single, false);
        var massResults = sendEmail(mass, false);
        int s = 0, k = 0;
        var merged = new List<SendEmailResult>(all.Select(m => m is MassEmailMessage ? massResults[k++] : singleResults[s++]));
        if (allOrNothing && merged.Any(r => !r.isSuccess())) throw EmailException.For(merged);
        return merged;
    }

    public abstract partial class Email
    {
        public string templateId { get; set; }
        public string replyTo { get; set; }
        public string senderDisplayName { get; set; }
        public bool saveAsActivity { get; set; } = true;
        public bool useSignature { get; set; } = true;
        public bool bccSender { get; set; }

        public void setBccSender(bool value) => bccSender = value;
        public bool getBccSender() => bccSender;
        public void setReplyTo(string value) => replyTo = value;
        public string getReplyTo() => replyTo;
        public void setSaveAsActivity(bool value) => saveAsActivity = value;
        public bool getSaveAsActivity() => saveAsActivity;
        public void setSenderDisplayName(string value) => senderDisplayName = value;
        public string getSenderDisplayName() => senderDisplayName;
        public void setTemplateId(ID value) => templateId = value?.ToString();
        [global::System.Runtime.CompilerServices.OverloadResolutionPriority(1)] public void setTemplateId(string value) => templateId = IdText(value);
        public string getTemplateId() => templateId;
        public void setUseSignature(bool value) => useSignature = value;
        public bool getUseSignature() => useSignature;
    }

    public interface InboundEmailHandler
    {
        InboundEmailResult handleInboundEmail(InboundEmail email, InboundEnvelope envelope);
    }

    public class InboundEmailResult
    {
        public string message { get; set; }
        public bool success { get; set; } = true;
    }

    public class InboundEnvelope
    {
        public string fromAddress { get; set; }
        public string toAddress { get; set; }
    }

    public class InboundEmail
    {
        public List<BinaryAttachment> binaryAttachments { get; set; }
        public List<string> ccAddresses { get; set; }
        public string fromAddress { get; set; }
        public string fromName { get; set; }
        public List<Header> headers { get; set; }
        public string htmlBody { get; set; }
        public bool htmlBodyIsTruncated { get; set; }
        public string inReplyTo { get; set; }
        public string messageId { get; set; }
        public string plainTextBody { get; set; }
        public bool plainTextBodyIsTruncated { get; set; }
        public List<string> references { get; set; }
        public string replyTo { get; set; }
        public string subject { get; set; }
        public List<TextAttachment> textAttachments { get; set; }
        public List<string> toAddresses { get; set; }

        public class Header
        {
            public string name { get; set; }
            public string value { get; set; }
        }

        public class BinaryAttachment
        {
            public Blob body { get; set; }
            public string fileName { get; set; }
            public List<Header> headers { get; set; }
            public string mimeTypeSubType { get; set; }
        }

        public class TextAttachment
        {
            public string body { get; set; }
            public bool bodyIsTruncated { get; set; }
            public string charset { get; set; }
            public string fileName { get; set; }
            public List<Header> headers { get; set; }
            public string mimeTypeSubType { get; set; }
        }
    }
}
