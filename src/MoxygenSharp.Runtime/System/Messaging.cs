using Apex.SObjects;
using global::System.Text.RegularExpressions;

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
    private static readonly List<MassEmailMessage> SentMass = new();
    private static readonly Regex MergeFieldPattern = new(@"\{!\s*([^}]+?)\s*\}", RegexOptions.CultureInvariant);

    public static List<SingleEmailMessage> sentEmails() => new(Sent);

    public static List<MassEmailMessage> sentMassEmails() => new(SentMass);

    public static void reset()
    {
        Sent.clear();
        SentMass.clear();
    }

    public static SingleEmailMessage renderStoredEmailTemplate(string templateId, string whoId, string whatId) =>
        renderStoredEmailTemplate(ParseId(templateId), ParseId(whoId), ParseId(whatId));

    public static SingleEmailMessage renderStoredEmailTemplate(ID templateId, ID whoId, ID whatId)
    {
        var template = LoadEmailTemplate(templateId);
        var who = LoadRecord(whoId);
        var what = LoadRecord(whatId);
        Limits.recordQuery(1 + (who != null ? 1 : 0) + (what != null ? 1 : 0));

        var rendered = new SingleEmailMessage();
        rendered.setTemplateId(templateId);
        rendered.setTargetObjectId(whoId);
        rendered.setWhatId(whatId);
        if (!string.IsNullOrEmpty(template.Name))
        {
            rendered.setTemplateName(template.Name);
        }

        var subject = RenderMergeFields(FieldText(template, "Subject"), who, what);
        var body = RenderMergeFields(FieldText(template, "Body"), who, what);
        rendered.setSubject(subject);
        rendered.setPlainTextBody(body);
        rendered.setHtmlBody(LooksLikeHtml(body) ? body : string.Empty);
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
                ApplyTemplateIfNeeded(message);
                ApplyTreatBodiesAsTemplate(message);
                var failure = OptOutFailure(message);
                if (failure != null)
                {
                    results.add(failure);
                    continue;
                }

                SaveActivityIfNeeded(message);
                Sent.add(message);
                results.add(new SendEmailResult { success = true });
            }
        }

        return results.ToArray();
    }

    public static SendEmailResult[] sendEmail(MassEmailMessage[] messages) => sendEmail(messages, true);

    public static SendEmailResult[] sendEmail(List<MassEmailMessage> messages) => sendEmail(messages, true);

    public static SendEmailResult[] sendEmail(MassEmailMessage[] messages, bool allOrNothing)
    {
        var list = new List<MassEmailMessage>();
        if (messages != null)
        {
            foreach (var message in messages)
            {
                list.add(message);
            }
        }

        return sendEmail(list, allOrNothing);
    }

    public static SendEmailResult[] sendEmail(List<MassEmailMessage> messages, bool allOrNothing)
    {
        var results = new List<SendEmailResult>();
        if (messages != null)
        {
            foreach (var message in messages)
            {
                CaptureMassEmail(message);
                SentMass.add(message);
                results.add(new SendEmailResult { success = true });
            }
        }

        return results.ToArray();
    }

    public class SendEmailResult
    {
        public bool success { get; set; }
        public List<SendEmailError> errors { get; set; } = new();
        public bool isSuccess() => success;
        public List<SendEmailError> getErrors() => errors ?? new List<SendEmailError>();
    }

    public class SendEmailError
    {
        public string message { get; set; }
        public string statusCode { get; set; }
        public string targetObjectId { get; set; }
        public string getMessage() => message;
        public string getStatusCode() => statusCode;
        public string getTargetObjectId() => targetObjectId;
        public List<string> getFields() => new();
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
        private Map<string, string> customHeaders;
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
        public void setCustomHeaders(Map<string, string> values)
        {
            if (values == null)
            {
                customHeaders = null;
                return;
            }

            customHeaders = new Map<string, string>();
            foreach (var key in values.keySet())
            {
                var name = key ?? string.Empty;
                if (!name.StartsWith("X-SFDC-X-", StringComparison.OrdinalIgnoreCase))
                {
                    name = "X-SFDC-X-" + name;
                }

                customHeaders.put(name, values.get(key));
            }
        }

        public Map<string, string> getCustomHeaders() =>
            customHeaders == null ? null : new Map<string, string>(customHeaders);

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

    public class MassEmailMessage
    {
        private string description;
        private string templateId;
        private List<ID> targetObjectIds = new();
        private List<ID> whatIds = new();
        private bool saveAsActivity = true;
        private bool useSignature = true;
        private string senderDisplayName;
        private string replyTo;

        public void setDescription(string value) => description = value;
        public string getDescription() => description;
        public void setTemplateId(ID value) => templateId = value?.ToString();
        public void setTemplateId(string value) => templateId = value;
        public string getTemplateId() => templateId;
        public void setTargetObjectIds(ID[] values) => targetObjectIds = CopyIds(values);
        public void setTargetObjectIds(List<ID> values) => targetObjectIds = CopyIds(values);
        public void setTargetObjectIds(string[] values) => targetObjectIds = CopyIds(values);
        public void setTargetObjectIds(List<string> values) => targetObjectIds = CopyIds(values);
        public List<ID> getTargetObjectIds() => targetObjectIds;
        public void setWhatIds(ID[] values) => whatIds = CopyIds(values);
        public void setWhatIds(List<ID> values) => whatIds = CopyIds(values);
        public void setWhatIds(string[] values) => whatIds = CopyIds(values);
        public void setWhatIds(List<string> values) => whatIds = CopyIds(values);
        public List<ID> getWhatIds() => whatIds;
        public void setSaveAsActivity(bool value) => saveAsActivity = value;
        public bool getSaveAsActivity() => saveAsActivity;
        public void setUseSignature(bool value) => useSignature = value;
        public bool getUseSignature() => useSignature;
        public void setSenderDisplayName(string value) => senderDisplayName = value;
        public string getSenderDisplayName() => senderDisplayName;
        public void setReplyTo(string value) => replyTo = value;
        public string getReplyTo() => replyTo;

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
    }

    private static void ApplyTreatBodiesAsTemplate(SingleEmailMessage message)
    {
        if (message == null || !message.getTreatBodiesAsTemplate())
        {
            return;
        }

        var who = LoadRecord(ParseId(message.getTargetObjectId()));
        var what = LoadRecord(ParseId(message.getWhatId()));
        var loaded = (who != null ? 1 : 0) + (what != null ? 1 : 0);
        if (loaded > 0)
        {
            Limits.recordQuery(loaded);
        }
        if (!string.IsNullOrEmpty(message.getSubject()))
        {
            message.setSubject(RenderMergeFields(message.getSubject(), who, what));
        }

        if (!string.IsNullOrEmpty(message.getPlainTextBody()))
        {
            message.setPlainTextBody(RenderMergeFields(message.getPlainTextBody(), who, what));
        }

        if (!string.IsNullOrEmpty(message.getHtmlBody()))
        {
            message.setHtmlBody(RenderMergeFields(message.getHtmlBody(), who, what));
        }
    }

    private static SendEmailResult OptOutFailure(SingleEmailMessage message)
    {
        if (message == null || !EnforcesOptOut(message.getOptOutPolicy()))
        {
            return null;
        }

        var target = LoadRecord(ParseId(message.getTargetObjectId()));
        if (!IsOptedOutRecipient(target))
        {
            return null;
        }

        var error = new SendEmailError
        {
            statusCode = "EMAIL_OPTED_OUT",
            message = "A single email message was sent with the REJECT setting in the optOutPolicy field to recipients that have opted out from receiving email.",
            targetObjectId = message.getTargetObjectId()
        };
        var result = new SendEmailResult { success = false };
        result.errors.add(error);
        return result;
    }

    private static bool EnforcesOptOut(string policy) =>
        string.Equals(policy, "FILTER", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(policy, "REJECT", StringComparison.OrdinalIgnoreCase);

    private static bool IsOptedOutRecipient(SObject record)
    {
        if (record == null)
        {
            return false;
        }

        if (!string.Equals(record.ApiName, "Contact", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(record.ApiName, "Lead", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var value = record.get("HasOptedOutOfEmail");
        if (value is bool flag)
        {
            return flag;
        }

        return value != null && Convert.ToBoolean(value);
    }

    private static void SaveActivityIfNeeded(SingleEmailMessage message)
    {
        if (message == null || !message.getSaveAsActivity())
        {
            return;
        }

        var whoId = ParseId(message.getTargetObjectId());
        var who = LoadRecord(whoId);
        if (who == null)
        {
            return;
        }

        if (!string.Equals(who.ApiName, "Contact", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(who.ApiName, "Lead", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var task = new Task
        {
            WhoId = whoId,
            WhatId = ParseId(message.getWhatId()),
            Subject = "Email: " + (message.getSubject() ?? string.Empty),
            Status = "Completed",
            Description = message.getPlainTextBody() ?? message.getHtmlBody()
        };
        Database.insert(task);
    }

    private static void ApplyTemplateIfNeeded(SingleEmailMessage message)
    {
        if (message == null)
        {
            return;
        }

        var templateId = ParseId(message.getTemplateId());
        if (templateId == null)
        {
            return;
        }

        var needsSubject = string.IsNullOrEmpty(message.getSubject());
        var needsPlain = string.IsNullOrEmpty(message.getPlainTextBody());
        var needsHtml = string.IsNullOrEmpty(message.getHtmlBody());
        if (!needsSubject && !needsPlain && !needsHtml)
        {
            return;
        }

        SingleEmailMessage rendered;
        try
        {
            rendered = renderStoredEmailTemplate(templateId, ParseId(message.getTargetObjectId()), ParseId(message.getWhatId()));
        }
        catch (QueryException)
        {
            return;
        }

        if (needsSubject)
        {
            message.setSubject(rendered.getSubject());
        }

        if (needsPlain)
        {
            message.setPlainTextBody(rendered.getPlainTextBody());
        }

        if (needsHtml)
        {
            message.setHtmlBody(rendered.getHtmlBody());
        }

        if (string.IsNullOrEmpty(message.getTemplateName()) && !string.IsNullOrEmpty(rendered.getTemplateName()))
        {
            message.setTemplateName(rendered.getTemplateName());
        }
    }

    private static void CaptureMassEmail(MassEmailMessage message)
    {
        if (message == null)
        {
            return;
        }

        var templateId = ParseId(message.getTemplateId());
        var targets = message.getTargetObjectIds() ?? new List<ID>();
        var whatIds = message.getWhatIds() ?? new List<ID>();
        for (var i = 0; i < targets.size(); i++)
        {
            var whoId = targets[i];
            var whatId = i < whatIds.size() ? whatIds[i] : null;
            var rendered = templateId == null
                ? new SingleEmailMessage()
                : renderStoredEmailTemplate(templateId, whoId, whatId);
            rendered.setTargetObjectId(whoId);
            rendered.setWhatId(whatId);
            rendered.setSaveAsActivity(message.getSaveAsActivity());
            rendered.setUseSignature(message.getUseSignature());
            rendered.setSenderDisplayName(message.getSenderDisplayName());
            rendered.setReplyTo(message.getReplyTo());
            Sent.add(rendered);
        }
    }

    private static SObject LoadEmailTemplate(ID templateId)
    {
        if (templateId == null)
        {
            throw new QueryException("Email template id is required");
        }

        var template = SafeGetById(templateId);
        if (template == null || !string.Equals(template.ApiName, "EmailTemplate", StringComparison.OrdinalIgnoreCase))
        {
            throw new QueryException("List has no rows for assignment to SObject");
        }

        return template;
    }

    private static SObject LoadRecord(ID id) => SafeGetById(id);

    private static SObject SafeGetById(ID id)
    {
        if (id == null)
        {
            return null;
        }

        try
        {
            return LocalDatabase.GetById(id);
        }
        catch (global::System.Exception)
        {
            // Moxygen DataStore.getById throws when that SObject type has no rows yet.
            return null;
        }
    }

    private static ID ParseId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return ID.valueOf(value);
    }

    private static string FieldText(SObject record, string fieldName)
    {
        var value = record?.get(fieldName);
        return FormatMergeValue(value);
    }

    private static string RenderMergeFields(string content, SObject who, SObject what)
    {
        if (string.IsNullOrEmpty(content))
        {
            return content ?? string.Empty;
        }

        return MergeFieldPattern.Replace(content, match =>
        {
            var expression = match.Groups[1].Value.Trim();
            var comma = expression.IndexOf(',');
            if (comma >= 0)
            {
                expression = expression.Substring(0, comma).Trim();
            }

            return ResolveMergeField(expression, who, what);
        });
    }

    private static string ResolveMergeField(string expression, SObject who, SObject what)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return string.Empty;
        }

        var parts = expression.Split('.');
        if (parts.Length == 0)
        {
            return string.Empty;
        }

        var root = parts[0];
        SObject record = null;
        var fieldStart = 1;
        if (string.Equals(root, "recipient", StringComparison.OrdinalIgnoreCase))
        {
            record = who;
        }
        else if (string.Equals(root, "relatedTo", StringComparison.OrdinalIgnoreCase))
        {
            record = what;
        }
        else if (who != null && string.Equals(who.ApiName, root, StringComparison.OrdinalIgnoreCase))
        {
            record = who;
        }
        else if (what != null && string.Equals(what.ApiName, root, StringComparison.OrdinalIgnoreCase))
        {
            record = what;
        }
        else if (who != null)
        {
            record = who.getSObject(root);
            fieldStart = 1;
            if (record != null)
            {
                return FormatMergeValue(ReadPath(record, parts, fieldStart));
            }
        }

        if (record == null && what != null)
        {
            record = what.getSObject(root);
            if (record != null)
            {
                return FormatMergeValue(ReadPath(record, parts, 1));
            }
        }

        if (record == null)
        {
            // Salesforce classic templates render unresolved merge fields as blank.
            return string.Empty;
        }

        return FormatMergeValue(ReadPath(record, parts, fieldStart));
    }

    private static object ReadPath(SObject record, string[] parts, int start)
    {
        if (record == null)
        {
            return null;
        }

        if (start >= parts.Length)
        {
            return record.get("Name") ?? record.Id;
        }

        object current = record;
        for (var i = start; i < parts.Length; i++)
        {
            if (current is not SObject currentRecord)
            {
                return null;
            }

            if (i == parts.Length - 1)
            {
                return currentRecord.get(parts[i]);
            }

            current = currentRecord.getSObject(parts[i]);
        }

        return current;
    }

    private static string FormatMergeValue(object value)
    {
        if (value == null)
        {
            return string.Empty;
        }

        if (value is Blob blob)
        {
            return blob.toString();
        }

        return Convert.ToString(value) ?? string.Empty;
    }

    private static bool LooksLikeHtml(string value) =>
        !string.IsNullOrEmpty(value) && value.IndexOf('<') >= 0 && value.IndexOf('>') > value.IndexOf('<');
}
