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
        private string targetObjectId;

        public void setSubject(string value) => subject = value;
        public string getSubject() => subject;
        public void setPlainTextBody(string value) => plainTextBody = value;
        public string getPlainTextBody() => plainTextBody;
        public void setHtmlBody(string value) => htmlBody = value;
        public string getHtmlBody() => htmlBody;
        public void setToAddresses(List<string> values) => toAddresses = values ?? new List<string>();
        public void setToAddresses(string[] values) => setToAddresses(values == null ? null : new List<string>(values));
        public List<string> getToAddresses() => toAddresses;
        public void setTargetObjectId(ID value) => targetObjectId = value?.ToString();
        public void setTargetObjectId(string value) => targetObjectId = value;
        public string getTargetObjectId() => targetObjectId;
        public void setFileAttachments(EmailFileAttachment[] attachments) => fileAttachments = attachments ?? Array.Empty<EmailFileAttachment>();
        public EmailFileAttachment[] getFileAttachments() => fileAttachments;
        private EmailFileAttachment[] fileAttachments = Array.Empty<EmailFileAttachment>();
        public void setSaveAsActivity(bool value) { }
        public void setUseSignature(bool value) { }
        public void setSenderDisplayName(string value) { }
        public void setReplyTo(string value) { }
    }
}
