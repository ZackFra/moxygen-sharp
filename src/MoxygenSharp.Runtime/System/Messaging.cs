namespace Apex.System;

public class Messaging
{
    public class CustomNotification
    {
        private string title;
        private string body;
        public void setTitle(string value) => title = value;
        public void setBody(string value) => body = value;
        public string getTitle() => title;
        public string getBody() => body;
        public void send(Set<string> users) { }
    }

    private static readonly List<SingleEmailMessage> Sent = new();

    public static List<SingleEmailMessage> sentEmails() => new(Sent);

    public static void reset() => Sent.clear();

    public static SingleEmailMessage renderStoredEmailTemplate(ID templateId, ID whoId, ID whatId)
    {
        var rendered = new SingleEmailMessage();
        rendered.setSubject("Template");
        rendered.setHtmlBody(string.Empty);
        rendered.setPlainTextBody(string.Empty);
        return rendered;
    }

    public static SendEmailResult[] sendEmail(SingleEmailMessage[] messages) => sendEmail(messages, true);

    public static SendEmailResult[] sendEmail(List<SingleEmailMessage> messages) => sendEmail(messages, true);

    public static SendEmailResult[] sendEmail(SingleEmailMessage[] messages, bool allOrNothing)
    {
        var list = new List<SingleEmailMessage>();
        if (messages != null)
        {
            foreach (var message in messages)
            {
                list.add(message);
            }
        }

        return sendEmail(list, allOrNothing);
    }

    public static SendEmailResult[] sendEmail(List<SingleEmailMessage> messages, bool allOrNothing)
    {
        var results = new List<SendEmailResult>();
        if (messages != null)
        {
            foreach (var message in messages)
            {
                Sent.add(message);
                results.add(new SendEmailResult { success = true });
            }
        }

        return results.ToArray();
    }

    public class SendEmailResult
    {
        public bool success { get; set; }
        public bool isSuccess() => success;
        public List<SendEmailError> getErrors() => new();
    }

    public class SendEmailError
    {
        public string getMessage() => null;
    }

    public class EmailFileAttachment
    {
        private string fileName;
        private Blob body;
        private string contentType;
        public void setFileName(string value) => fileName = value;
        public string getFileName() => fileName;
        public void setBody(Blob value) => body = value;
        public Blob getBody() => body;
        public void setContentType(string value) => contentType = value;
        public string getContentType() => contentType;
    }

    public class SingleEmailMessage
    {
        private string subject;
        private string plainTextBody;
        private string htmlBody;
        private List<string> toAddresses = new();
        private List<string> ccAddresses = new();
        private List<string> bccAddresses = new();
        private string targetObjectId;
        private string whatId;
        private string replyTo;
        private string senderDisplayName;
        private string orgWideEmailAddressId;
        private string charset;
        private string inReplyTo;
        private string references;
        private string templateId;
        private string templateName;
        private string emailPriority = "Normal";
        private string optOutPolicy = "SEND";
        private bool saveAsActivity = true;
        private bool useSignature = true;
        private bool bccSender;
        private bool treatBodiesAsTemplate;
        private bool treatTargetObjectAsRecipient = true;
        private EmailFileAttachment[] fileAttachments = Array.Empty<EmailFileAttachment>();
        private List<ID> documentAttachments = new();
        private List<string> entityAttachments = new();

        public void setSubject(string value) => subject = value;
        public string getSubject() => subject;
        public void setPlainTextBody(string value) => plainTextBody = value;
        public string getPlainTextBody() => plainTextBody;
        public void setHtmlBody(string value) => htmlBody = value;
        public string getHtmlBody() => htmlBody;
        public void setToAddresses(List<string> values) => toAddresses = values ?? new List<string>();
        public void setToAddresses(string[] values) => setToAddresses(values == null ? null : new List<string>(values));
        public List<string> getToAddresses() => toAddresses;
        public void setCcAddresses(List<string> values) => ccAddresses = values ?? new List<string>();
        public void setCcAddresses(string[] values) => setCcAddresses(values == null ? null : new List<string>(values));
        public List<string> getCcAddresses() => ccAddresses;
        public void setBccAddresses(List<string> values) => bccAddresses = values ?? new List<string>();
        public void setBccAddresses(string[] values) => setBccAddresses(values == null ? null : new List<string>(values));
        public List<string> getBccAddresses() => bccAddresses;
        public void setTargetObjectId(ID value) => targetObjectId = value?.ToString();
        public void setTargetObjectId(string value) => targetObjectId = value;
        public string getTargetObjectId() => targetObjectId;
        public void setWhatId(ID value) => whatId = value?.ToString();
        public void setWhatId(string value) => whatId = value;
        public string getWhatId() => whatId;
        public void setFileAttachments(EmailFileAttachment[] attachments) => fileAttachments = attachments ?? Array.Empty<EmailFileAttachment>();
        public EmailFileAttachment[] getFileAttachments() => fileAttachments;
        public void setSaveAsActivity(bool value) => saveAsActivity = value;
        public bool getSaveAsActivity() => saveAsActivity;
        public void setUseSignature(bool value) => useSignature = value;
        public bool getUseSignature() => useSignature;
        public void setSenderDisplayName(string value) => senderDisplayName = value;
        public string getSenderDisplayName() => senderDisplayName;
        public void setReplyTo(string value) => replyTo = value;
        public string getReplyTo() => replyTo;
        public void setOrgWideEmailAddressId(ID value) => orgWideEmailAddressId = value?.ToString();
        public void setOrgWideEmailAddressId(string value) => orgWideEmailAddressId = value;
        public string getOrgWideEmailAddressId() => orgWideEmailAddressId;
        public void setCharset(string value) => charset = value;
        public string getCharset() => charset;
        public void setInReplyTo(string value) => inReplyTo = value;
        public string getInReplyTo() => inReplyTo;
        public void setBccSender(bool value) => bccSender = value;
        public bool getBccSender() => bccSender;
        public void setEmailPriority(string value) => emailPriority = value;
        public string getEmailPriority() => emailPriority;
        public void setReferences(string value) => references = value;
        public string getReferences() => references;
        public void setTemplateId(ID value) => templateId = value?.ToString();
        public void setTemplateId(string value) => templateId = value;
        public string getTemplateId() => templateId;
        public void setTemplateName(string value) => templateName = value;
        public string getTemplateName() => templateName;
        public void setDocumentAttachments(ID[] values) => documentAttachments = CopyIds(values);
        public void setDocumentAttachments(List<ID> values) => documentAttachments = CopyIds(values);
        public void setDocumentAttachments(string[] values) => documentAttachments = CopyIds(values);
        public void setDocumentAttachments(List<string> values) => documentAttachments = CopyIds(values);
        public List<ID> getDocumentAttachments() => documentAttachments;
        public void setEntityAttachments(List<string> values) => entityAttachments = CopyStrings(values);
        public void setEntityAttachments(string[] values) => entityAttachments = CopyStrings(values);
        public void setEntityAttachments(List<ID> values) => entityAttachments = CopyStrings(values);
        public void setEntityAttachments(ID[] values) => entityAttachments = CopyStrings(values);
        public List<string> getEntityAttachments() => entityAttachments;
        public void setOptOutPolicy(string value) => optOutPolicy = value;
        public string getOptOutPolicy() => optOutPolicy;
        public void setTreatBodiesAsTemplate(bool value) => treatBodiesAsTemplate = value;
        public bool getTreatBodiesAsTemplate() => treatBodiesAsTemplate;
        public void setTreatTargetObjectAsRecipient(bool value) => treatTargetObjectAsRecipient = value;
        public bool getTreatTargetObjectAsRecipient() => treatTargetObjectAsRecipient;

        private static List<ID> CopyIds(IEnumerable<ID> values)
        {
            var copy = new List<ID>();
            if (values != null)
            {
                foreach (var value in values)
                {
                    copy.add(value);
                }
            }

            return copy;
        }

        private static List<ID> CopyIds(IEnumerable<string> values)
        {
            var copy = new List<ID>();
            if (values != null)
            {
                foreach (var value in values)
                {
                    copy.add(value);
                }
            }

            return copy;
        }

        private static List<string> CopyStrings(IEnumerable<string> values)
        {
            var copy = new List<string>();
            if (values != null)
            {
                foreach (var value in values)
                {
                    copy.add(value);
                }
            }

            return copy;
        }

        private static List<string> CopyStrings(IEnumerable<ID> values)
        {
            var copy = new List<string>();
            if (values != null)
            {
                foreach (var value in values)
                {
                    copy.add(value?.ToString());
                }
            }

            return copy;
        }
    }
}
