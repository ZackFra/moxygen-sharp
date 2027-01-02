using Apex.SObjects;
using global::System.Text.RegularExpressions;

namespace Apex.System;

public partial class Messaging
{
    public partial class CustomNotification
    {
        private string title;
        private string body;
        public CustomNotification() { }
        public CustomNotification(string typeId, string title, string body, string targetId) { this.title = title; this.body = body; }
        public void setTitle(string value) => title = value;
        public void setBody(string value) => body = value;
        public string getTitle() => title;
        public string getBody() => body;
        public void send(Set<string> users) { }
    }

    private static readonly List<SingleEmailMessage> Sent = new();
    private static readonly List<MassEmailMessage> SentMass = new();
    private static readonly Regex MergeFieldPattern = new(@"\{!\s*([^}]+?)\s*\}", RegexOptions.CultureInvariant);

    // Licensed-org documented defaults. Developer Edition limits are edition-specific,
    // and this runtime has no org edition.
    private const int MassEmailTargetIdLimit = 250;
    private const int DailyMassEmailLimit = 5000;
    private const int SingleEmailRecipientLimit = 150;
    private const int SingleEmailToLimit = 100;
    private const int SingleEmailCcLimit = 25;
    private const int SingleEmailBccLimit = 25;
    // Apex and SOAP docs cap each of toAddresses, ccAddresses, and bccAddresses
    // at 4,000 bytes and do not name an encoding. Salesforce string fields are
    // stored as Unicode and Blob.valueOf uses UTF-8, so this runtime measures
    // UTF-8 bytes. EmailMessage stores those recipient lists as a
    // semicolon-separated string, so the serialized address list includes the
    // ';' separators. A field of exactly 4,000 bytes still sends.
    private const int SingleEmailAddressFieldByteLimit = 4000;
    private const string SingleEmailAddressSeparator = ";";
    private const int DailySingleEmailLimit = 5000;
    private static int massEmailRecipientsUsed;
    private static global::System.DateTime? massEmailDayUtc;
    private static int singleEmailRecipientsUsed;
    private static int singleEmailReserved;
    internal const int SingleEmailLimit = DailySingleEmailLimit;
    internal static int SingleEmailUsed => singleEmailRecipientsUsed;
    private static global::System.DateTime? singleEmailDayUtc;

    public static List<SingleEmailMessage> sentEmails() => new(Sent);

    public static List<MassEmailMessage> sentMassEmails() => new(SentMass);

    public static void reset()
    {
        Sent.clear();
        SentMass.clear();
        massEmailRecipientsUsed = 0;
        massEmailDayUtc = null;
        singleEmailRecipientsUsed = 0;
        singleEmailReserved = 0;
        singleEmailDayUtc = null;
        Limits.resetEmailInvocations();
    }

    public static void reserveSingleEmailCapacity(int amountReserved)
    {
        EnsureSingleEmailDay();
        if (amountReserved < 0)
        {
            throw new IllegalArgumentException("amountReserved must be zero or greater.");
        }

        // Reservations accumulate within a transaction.
        if (singleEmailRecipientsUsed + (long)singleEmailReserved + amountReserved > DailySingleEmailLimit)
        {
            throw new HandledException("The daily limit for the org would be exceeded by this request.");
        }

        singleEmailReserved += amountReserved;
    }

    public static void reserveMassEmailCapacity(int amountReserved)
    {
        EnsureMassEmailDay();
        if (amountReserved < 0)
        {
            throw new IllegalArgumentException("amountReserved must be zero or greater.");
        }

        if (massEmailRecipientsUsed + amountReserved > DailyMassEmailLimit)
        {
            throw new HandledException("The daily limit for the org would be exceeded by this request.");
        }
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

    public static List<RenderEmailTemplateBodyResult> renderEmailTemplate(string whoId, string whatId, List<string> bodies)
    {
        var results = new List<RenderEmailTemplateBodyResult>();
        var items = bodies ?? new List<string>();
        if (items.size() == 0)
        {
            return results;
        }

        var who = LoadRecord(ParseId(whoId));
        var what = LoadRecord(ParseId(whatId));
        var rows = (who != null ? 1 : 0) + (what != null ? 1 : 0);
        foreach (var body in items)
        {
            // Salesforce counts one SOQL query per supplied body.
            Limits.recordQuery(rows);
            var result = new RenderEmailTemplateBodyResult();
            result.success = true;
            result.mergedBody = RenderMergeFields(body, who, what);
            results.add(result);
        }

        return results;
    }

    public static List<RenderEmailTemplateBodyResult> renderEmailTemplate(string whoId, string whatId, string[] bodies) =>
        renderEmailTemplate(whoId, whatId, CopyBodies(bodies));

    public static List<SendEmailResult> sendEmail(SingleEmailMessage[] messages) => sendEmail(messages, true);

    public static List<SendEmailResult> sendEmail(List<SingleEmailMessage> messages) => sendEmail(messages, true);

    public static List<SendEmailResult> sendEmail(SingleEmailMessage[] messages, bool allOrNothing)
    {
        if (messages == null) throw new IllegalArgumentException("null is not a valid list.");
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

    public static List<SendEmailResult> sendEmail(List<SingleEmailMessage> messages, bool allOrNothing)
    {
        if (messages == null) throw new IllegalArgumentException("null is not a valid list.");
        Limits.recordEmailInvocation();
        EnsureSingleEmailDay();
        var results = new List<SendEmailResult>();
        var deliveries = new List<(SingleEmailMessage Message, int Billable)>();
        var filterPlans = new List<OptOutFilterPlan>();
        SendEmailResult firstFailure = null;
        var pendingBillable = 0;
        if (messages != null)
        {
            foreach (var message in messages)
            {
                ApplyTemplateIfNeeded(message);
                ApplyTreatBodiesAsTemplate(message);
                var limitFailure = EvaluateSingleEmailLimits(message, pendingBillable);
                if (limitFailure == null && message != null && message.getTargetObjectId() == null &&
                    AddressCount(message.getToAddresses()) + AddressCount(message.getCcAddresses()) + AddressCount(message.getBccAddresses()) == 0)
                    limitFailure = MassEmailFailure("REQUIRED_FIELD_MISSING", allOrNothing ? "SendEmail failed. First exception on row 0; first error: REQUIRED_FIELD_MISSING, Add a recipient (To, CC, or BCC) to send an email.: []" : "Add a recipient (To, CC, or BCC) to send an email.");
                if (limitFailure == null && !allOrNothing && message?.getTargetObjectId() is { Length: 15 or 18 } target && target.StartsWith("003") && CorpusApiRuntime.IsDeletedHandler != null && LoadRecord(ID.valueOf(target)) == null)
                    limitFailure = MassEmailFailure("INVALID_CROSS_REFERENCE_KEY", "invalid cross reference id");
                if (limitFailure != null)
                {
                    results.add(limitFailure);
                    firstFailure ??= limitFailure;
                    continue;
                }

                var evaluation = EvaluateOptOut(message);
                if (evaluation.Failure != null)
                {
                    results.add(evaluation.Failure);
                    firstFailure ??= evaluation.Failure;
                    continue;
                }

                var billable = CountBillableSingleRecipients(message);
                pendingBillable += billable;
                deliveries.add((message, billable));
                filterPlans.add(evaluation.FilterPlan);
                results.add(new SendEmailResult { success = true });
            }
        }

        if (allOrNothing && firstFailure != null)
        {
            throw new EmailException(FirstErrorMessage(firstFailure));
        }

        for (var i = 0; i < deliveries.size(); i++)
        {
            var delivery = deliveries[i];
            ApplyFilterPlan(delivery.Message, filterPlans[i]);
            SaveActivityIfNeeded(delivery.Message);
            Sent.add(delivery.Message);
            singleEmailRecipientsUsed += delivery.Billable;
        }

        return results;
    }

    public static List<SendEmailResult> sendEmail(MassEmailMessage[] messages) => sendEmail(messages, true);

    public static List<SendEmailResult> sendEmail(List<MassEmailMessage> messages) => sendEmail(messages, true);

    public static List<SendEmailResult> sendEmail(MassEmailMessage[] messages, bool allOrNothing)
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

    public static List<SendEmailResult> sendEmail(List<MassEmailMessage> messages, bool allOrNothing)
    {
        Limits.recordEmailInvocation();
        EnsureMassEmailDay();
        var results = new List<SendEmailResult>();
        var deliveries = new List<(MassEmailMessage Message, int Billable)>();
        SendEmailResult firstFailure = null;
        var pendingBillable = 0;
        if (messages != null)
        {
            foreach (var message in messages)
            {
                var failure = EvaluateMassEmailLimits(message, pendingBillable);
                if (failure != null)
                {
                    results.add(failure);
                    firstFailure ??= failure;
                    continue;
                }

                var billable = CountBillableMassRecipients(message);
                pendingBillable += billable;
                deliveries.add((message, billable));
                results.add(new SendEmailResult { success = true });
            }
        }

        if (allOrNothing && firstFailure != null)
        {
            throw new EmailException(FirstErrorMessage(firstFailure));
        }

        foreach (var delivery in deliveries)
        {
            CaptureMassEmail(delivery.Message);
            SentMass.add(delivery.Message);
            massEmailRecipientsUsed += delivery.Billable;
        }

        return results;
    }

    public class SendEmailResult
    {
        public bool success { get; set; }
        public List<SendEmailError> errors { get; set; } = new();
        public bool isSuccess() => success;
        public List<SendEmailError> getErrors() => errors ?? new List<SendEmailError>();
    }

    public class SendEmailError : Database.Error
    {
        public string targetObjectId { get; set; }
        public string getTargetObjectId() => targetObjectId;
    }

    public class RenderEmailTemplateBodyResult
    {
        public bool success { get; set; }
        public string mergedBody { get; set; }
        public List<RenderEmailTemplateError> errors { get; set; } = new();
        public bool getSuccess() => success;
        public string getMergedBody() => mergedBody;
        public List<RenderEmailTemplateError> getErrors() => errors ?? new List<RenderEmailTemplateError>();
    }

    public class RenderEmailTemplateError
    {
        public string fieldName { get; set; }
        public string message { get; set; }
        public int offset { get; set; } = -1;
        public string statusCode { get; set; }
        public string getFieldName() => fieldName;
        public string getMessage() => message;
        public int getOffset() => offset;
        public string getStatusCode() => statusCode;
    }

    public class EmailFileAttachment
    {
        public string fileName { get; set; }
        public Blob body { get; set; }
        public string contentType { get; set; }
        public void setFileName(string value) => fileName = value;
        public string getFileName() => fileName;
        public void setBody(Blob value) => body = value;
        public Blob getBody() => body;
        public void setContentType(string value) => contentType = value;
        public string getContentType() => contentType;
        public bool inline { get; set; }
        public void setInline(bool value) => inline = value;
        public bool getInline() => inline;
        
    }

    public class SingleEmailMessage : Email
    {
        public string subject { get; set; }
        public string plainTextBody { get; set; }
        public string htmlBody { get; set; }
        public List<string> toAddresses { get; set; } = new();
        public List<string> ccAddresses { get; set; } = new();
        public List<string> bccAddresses { get; set; } = new();
        public string targetObjectId { get; set; }
        public string whatId { get; set; }
        public string orgWideEmailAddressId { get; set; }
        public string charset { get; set; }
        public string inReplyTo { get; set; }
        public string references { get; set; }
        public string templateName { get; set; }
        public string emailPriority { get; set; } = "Normal";
        public string optOutPolicy { get; set; } = "SEND";
        public bool treatBodiesAsTemplate { get; set; }
        public bool treatTargetObjectAsRecipient { get; set; } = true;
        public Map<string, string> customHeaders { get; set; }
        public EmailFileAttachment[] fileAttachments { get; set; } = Array.Empty<EmailFileAttachment>();
        public List<ID> documentAttachments { get; set; } = new();
        public List<string> entityAttachments { get; set; } = new();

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
        public void setFileAttachments(List<EmailFileAttachment> attachments) => setFileAttachments(attachments?.ToArray());
        public void setFileAttachments(EmailFileAttachment[] attachments) => fileAttachments = attachments ?? Array.Empty<EmailFileAttachment>();
        public EmailFileAttachment[] getFileAttachments() => fileAttachments;
        public void setOrgWideEmailAddressId(ID value) => orgWideEmailAddressId = value?.ToString();
        public void setOrgWideEmailAddressId(string value) => orgWideEmailAddressId = value;
        public string getOrgWideEmailAddressId() => orgWideEmailAddressId;
        public void setCharset(string value) => charset = value;
        public string getCharset() => charset;
        public void setInReplyTo(string value) => inReplyTo = value;
        public string getInReplyTo() => inReplyTo;
        public void setEmailPriority(string value) => emailPriority = value;
        public string getEmailPriority() => emailPriority;
        public void setReferences(string value) => references = value;
        public string getReferences() => references;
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

    public class MassEmailMessage : Email
    {
        private string description;
        private List<ID> targetObjectIds = new();
        private List<ID> whatIds = new();

        public void setDescription(string value) => description = value;
        public string getDescription() => description;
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

    private sealed class OptOutEvaluation
    {
        public SendEmailResult Failure { get; set; }
        public OptOutFilterPlan FilterPlan { get; set; }
    }

    private sealed class OptOutFilterPlan
    {
        public List<string> ToAddresses { get; set; }
        public List<string> CcAddresses { get; set; }
        public List<string> BccAddresses { get; set; }
    }

    private static OptOutEvaluation EvaluateOptOut(SingleEmailMessage message)
    {
        var evaluation = new OptOutEvaluation();
        if (message == null || !EnforcesOptOut(message.getOptOutPolicy()))
        {
            return evaluation;
        }

        var optedOut = CollectOptedOutRecipients(message);
        if (optedOut.Count == 0)
        {
            return evaluation;
        }

        if (string.Equals(message.getOptOutPolicy(), "REJECT", StringComparison.OrdinalIgnoreCase))
        {
            evaluation.Failure = OptOutFailure(optedOut[0].Id, message.getOptOutPolicy());
            return evaluation;
        }

        var plan = BuildFilterPlan(message, optedOut);
        if (!HasRemainingRecipient(message, plan, optedOut))
        {
            evaluation.Failure = OptOutFailure(optedOut[0].Id, message.getOptOutPolicy());
            return evaluation;
        }

        evaluation.FilterPlan = plan;
        return evaluation;
    }

    private static SendEmailResult OptOutFailure(string recipientId, string policy)
    {
        var setting = string.Equals(policy, "FILTER", StringComparison.OrdinalIgnoreCase) ? "FILTER" : "REJECT";
        var error = new SendEmailError
        {
            statusCode = "EMAIL_OPTED_OUT",
            message = "A single email message was sent with the " + setting + " setting in the optOutPolicy field to recipients that have opted out from receiving email.",
            targetObjectId = recipientId
        };
        var result = new SendEmailResult { success = false };
        result.errors.add(error);
        return result;
    }

    private static List<(string Id, SObject Record)> CollectOptedOutRecipients(SingleEmailMessage message)
    {
        var optedOut = new List<(string Id, SObject Record)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Consider(string recipientId)
        {
            if (!TryParseRecipientId(recipientId, out var parsedId))
            {
                return;
            }

            var normalizedId = parsedId.ToString();
            if (!seen.Add(normalizedId))
            {
                return;
            }

            var record = LoadCheckedRecipient(normalizedId);
            if (IsOptedOutRecipient(record))
            {
                optedOut.Add((record.Id?.ToString() ?? normalizedId, record));
            }
        }

        if (message.getTreatTargetObjectAsRecipient())
        {
            Consider(message.getTargetObjectId());
        }

        ConsiderAddressIds(message.getToAddresses(), Consider);
        ConsiderAddressIds(message.getCcAddresses(), Consider);
        ConsiderAddressIds(message.getBccAddresses(), Consider);
        return optedOut;
    }

    private static void ConsiderAddressIds(List<string> addresses, Action<string> consider)
    {
        if (addresses == null)
        {
            return;
        }

        foreach (var address in addresses)
        {
            if (TryParseRecipientId(address, out var id))
            {
                consider(id.ToString());
            }
        }
    }

    private static OptOutFilterPlan BuildFilterPlan(SingleEmailMessage message, List<(string Id, SObject Record)> optedOut)
    {
        return new OptOutFilterPlan
        {
            ToAddresses = FilterAddresses(message.getToAddresses(), optedOut),
            CcAddresses = FilterAddresses(message.getCcAddresses(), optedOut),
            BccAddresses = FilterAddresses(message.getBccAddresses(), optedOut)
        };
    }

    private static List<string> FilterAddresses(List<string> addresses, List<(string Id, SObject Record)> optedOut)
    {
        var remaining = new List<string>();
        if (addresses == null)
        {
            return remaining;
        }

        foreach (var address in addresses)
        {
            if (!IsOptedOutAddress(address, optedOut))
            {
                remaining.add(address);
            }
        }

        return remaining;
    }

    private static bool HasRemainingRecipient(
        SingleEmailMessage message,
        OptOutFilterPlan plan,
        List<(string Id, SObject Record)> optedOut)
    {
        if ((plan.ToAddresses != null && plan.ToAddresses.size() > 0) ||
            (plan.CcAddresses != null && plan.CcAddresses.size() > 0) ||
            (plan.BccAddresses != null && plan.BccAddresses.size() > 0))
        {
            return true;
        }

        if (!message.getTreatTargetObjectAsRecipient())
        {
            return false;
        }

        var targetId = message.getTargetObjectId();
        return !string.IsNullOrWhiteSpace(targetId) && !IsOptedOutAddress(targetId, optedOut);
    }

    private static void ApplyFilterPlan(SingleEmailMessage message, OptOutFilterPlan plan)
    {
        if (message == null || plan == null)
        {
            return;
        }

        message.setToAddresses(plan.ToAddresses);
        message.setCcAddresses(plan.CcAddresses);
        message.setBccAddresses(plan.BccAddresses);
    }

    private static bool IsOptedOutAddress(string address, List<(string Id, SObject Record)> optedOut)
    {
        if (!TryParseRecipientId(address, out var id))
        {
            return false;
        }

        foreach (var recipient in optedOut)
        {
            if (IdsEqual(id, recipient.Id) || IdsEqual(id, recipient.Record?.Id))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IdsEqual(ID left, string right)
    {
        if (left == null || string.IsNullOrWhiteSpace(right) || !TryParseRecipientId(right, out var parsed))
        {
            return false;
        }

        return left.Equals(parsed);
    }

    private static bool IdsEqual(ID left, ID right) => left != null && right != null && left.Equals(right);

    private static SObject LoadCheckedRecipient(string recipientId)
    {
        if (!TryParseRecipientId(recipientId, out var id))
        {
            return null;
        }

        var record = LoadRecord(id);
        return IsCheckedRecipientType(record) ? record : null;
    }

    private static bool TryParseRecipientId(string value, out ID id)
    {
        id = null;
        if (string.IsNullOrWhiteSpace(value) || value.IndexOf('@') >= 0)
        {
            return false;
        }

        try
        {
            id = ID.valueOf(value);
            return true;
        }
        catch (global::System.Exception)
        {
            return false;
        }
    }

    private static bool EnforcesOptOut(string policy) =>
        string.Equals(policy, "FILTER", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(policy, "REJECT", StringComparison.OrdinalIgnoreCase);

    private static bool IsCheckedRecipientType(SObject record) =>
        record != null &&
        (string.Equals(record.ApiName, "Contact", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(record.ApiName, "Lead", StringComparison.OrdinalIgnoreCase));

    private static bool IsOptedOutRecipient(SObject record)
    {
        if (!IsCheckedRecipientType(record))
        {
            return false;
        }

        var value = record.Peek("HasOptedOutOfEmail");
        if (value is bool flag)
        {
            return flag;
        }

        return value != null && Convert.ToBoolean(value);
    }

    private static string FirstErrorMessage(SendEmailResult result)
    {
        var errors = result?.getErrors();
        if (errors != null && errors.size() > 0 && !string.IsNullOrEmpty(errors[0].getMessage()))
        {
            return errors[0].getMessage();
        }

        return "SendEmail failed.";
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
        StandardRecordDefaults.Lenient(() => Database.insert(task));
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

    private static void EnsureMassEmailDay()
    {
        var today = global::System.DateTime.UtcNow.Date;
        if (massEmailDayUtc == today)
        {
            return;
        }

        massEmailDayUtc = today;
        massEmailRecipientsUsed = 0;
    }

    private static void EnsureSingleEmailDay()
    {
        var today = global::System.DateTime.UtcNow.Date;
        if (singleEmailDayUtc == today)
        {
            return;
        }

        singleEmailDayUtc = today;
        singleEmailRecipientsUsed = 0;
    }

    private static SendEmailResult EvaluateSingleEmailLimits(SingleEmailMessage message, int pendingBillable)
    {
        var toCount = AddressCount(message?.getToAddresses());
        var ccCount = AddressCount(message?.getCcAddresses());
        var bccCount = AddressCount(message?.getBccAddresses());
        if (toCount > SingleEmailToLimit ||
            ccCount > SingleEmailCcLimit ||
            bccCount > SingleEmailBccLimit ||
            toCount + ccCount + bccCount > SingleEmailRecipientLimit)
        {
            return MassEmailFailure("LIMIT_EXCEEDED", "Too many recipients.");
        }

        foreach (var (_, list) in new[] { ("toAddresses", message?.getToAddresses()), ("ccAddresses", message?.getCcAddresses()), ("bccAddresses", message?.getBccAddresses()) })
            if (list != null)
                foreach (var address in list)
                    if (!string.IsNullOrWhiteSpace(address) && !address.Contains('@') && !global::System.Text.RegularExpressions.Regex.IsMatch(address, "^[a-zA-Z0-9]{15}([a-zA-Z0-9]{3})?$"))
                        return MassEmailFailure("INVALID_EMAIL_ADDRESS", "Email address is invalid: " + address);

        var byteFailure = EvaluateSingleEmailAddressBytes(message);
        if (byteFailure != null)
        {
            return byteFailure;
        }

        var billable = CountBillableSingleRecipients(message);
        if (singleEmailRecipientsUsed + pendingBillable + billable > DailySingleEmailLimit)
        {
            return MassEmailFailure(
                "SINGLE_EMAIL_LIMIT_EXCEEDED",
                "The daily single email limit for the org would be exceeded by this request.");
        }

        return null;
    }

    private static int CountBillableSingleRecipients(SingleEmailMessage message)
    {
        if (message == null)
        {
            return 0;
        }

        // Every To/Cc/Bcc entry counts, including duplicates and internal-user emails.
        var count = AddressCount(message.getToAddresses()) +
                    AddressCount(message.getCcAddresses()) +
                    AddressCount(message.getBccAddresses());

        // An internal user's Id in setTargetObjectId is exempt. Other treated targets count.
        if (message.getTreatTargetObjectAsRecipient() &&
            TryParseRecipientId(message.getTargetObjectId(), out var targetId) &&
            !IsInternalUserRecipient(targetId))
        {
            count++;
        }

        return count;
    }

    private static int AddressCount(List<string> addresses) => addresses?.size() ?? 0;

    private static SendEmailResult EvaluateSingleEmailAddressBytes(SingleEmailMessage message)
    {
        if (AddressFieldUtf8Bytes(message?.getToAddresses()) > SingleEmailAddressFieldByteLimit)
        {
            return MassEmailFailure("LIMIT_EXCEEDED", "The toAddresses field exceeds 4,000 bytes.");
        }

        if (AddressFieldUtf8Bytes(message?.getCcAddresses()) > SingleEmailAddressFieldByteLimit)
        {
            return MassEmailFailure("LIMIT_EXCEEDED", "The ccAddresses field exceeds 4,000 bytes.");
        }

        if (AddressFieldUtf8Bytes(message?.getBccAddresses()) > SingleEmailAddressFieldByteLimit)
        {
            return MassEmailFailure("LIMIT_EXCEEDED", "The bccAddresses field exceeds 4,000 bytes.");
        }

        return null;
    }

    private static int AddressFieldUtf8Bytes(List<string> addresses)
    {
        if (addresses == null || addresses.size() == 0)
        {
            return 0;
        }

        var serialized = new global::System.Text.StringBuilder();
        for (var i = 0; i < addresses.size(); i++)
        {
            if (i > 0)
            {
                serialized.Append(SingleEmailAddressSeparator);
            }

            serialized.Append(addresses[i] ?? string.Empty);
        }

        return global::System.Text.Encoding.UTF8.GetByteCount(serialized.ToString());
    }

    private static SendEmailResult EvaluateMassEmailLimits(MassEmailMessage message, int pendingBillable)
    {
        var targets = message?.getTargetObjectIds() ?? new List<ID>();
        if (targets.size() > MassEmailTargetIdLimit)
        {
            return MassEmailFailure("LIMIT_EXCEEDED", "Too many target object ids.");
        }

        var recipientFailure = EvaluateMassEmailRecipientTypes(targets);
        if (recipientFailure != null)
        {
            return recipientFailure;
        }

        var whatIdFailure = EvaluateMassEmailWhatIds(message, targets);
        if (whatIdFailure != null)
        {
            return whatIdFailure;
        }

        var billable = CountBillableMassRecipients(message);
        if (massEmailRecipientsUsed + pendingBillable + billable > DailyMassEmailLimit)
        {
            return MassEmailFailure(
                "MASS_MAIL_LIMIT_EXCEEDED",
                "The daily mass email limit for the org would be exceeded by this request.");
        }

        return null;
    }

    private static SendEmailResult EvaluateMassEmailRecipientTypes(List<ID> targets)
    {
        string recipientType = null;
        foreach (var target in targets)
        {
            var typeName = EmailRecordTypeName(target);
            if (!IsMassEmailRecipientType(typeName))
            {
                return MassEmailFailure(
                    "INVALID_ID_FIELD",
                    "targetObjectIds must be contacts, leads, or users.");
            }

            if (recipientType == null)
            {
                recipientType = typeName;
            }
            else if (!string.Equals(recipientType, typeName, StringComparison.OrdinalIgnoreCase))
            {
                return MassEmailFailure(
                    "INVALID_ID_FIELD",
                    "All targetObjectIds for an email must be of the same type.");
            }
        }

        return null;
    }

    private static SendEmailResult EvaluateMassEmailWhatIds(MassEmailMessage message, List<ID> targets)
    {
        var whatIds = message?.getWhatIds() ?? new List<ID>();
        if (whatIds.size() == 0)
        {
            return null;
        }

        if (whatIds.size() != targets.size())
        {
            return MassEmailFailure(
                "INVALID_ID_FIELD",
                "If you specify whatIds, specify one for each targetObjectId.");
        }

        // SOAP sendEmail and Apex MassEmailMessage allow whatIds only with contacts.
        foreach (var target in targets)
        {
            var typeName = EmailRecordTypeName(target);
            if (string.Equals(typeName, "User", StringComparison.OrdinalIgnoreCase))
            {
                return MassEmailFailure(
                    "INVALID_ID_FIELD",
                    "WhatId is not available for sending emails to UserIds.");
            }

            if (!string.Equals(typeName, "Contact", StringComparison.OrdinalIgnoreCase))
            {
                return MassEmailFailure(
                    "INVALID_ID_FIELD",
                    "whatIds can be specified only when targetObjectIds are contacts.");
            }
        }

        foreach (var whatId in whatIds)
        {
            if (!IsMassEmailWhatIdType(EmailRecordTypeName(whatId)))
            {
                return MassEmailFailure(
                    "INVALID_ID_FIELD",
                    "Only contracts, cases, products and opportunities allowed for whatIds.");
            }
        }

        return null;
    }

    private static bool IsMassEmailRecipientType(string typeName) =>
        string.Equals(typeName, "Contact", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(typeName, "Lead", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(typeName, "User", StringComparison.OrdinalIgnoreCase);

    private static bool IsMassEmailWhatIdType(string typeName) =>
        string.Equals(typeName, "Contract", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(typeName, "Case", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(typeName, "Opportunity", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(typeName, "Product", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(typeName, "Product2", StringComparison.OrdinalIgnoreCase);

    private static string EmailRecordTypeName(ID id)
    {
        if (id == null)
        {
            return null;
        }

        var record = LoadRecord(id);
        if (record != null)
        {
            return record.ApiName;
        }

        var value = id.ToString();
        if (string.IsNullOrEmpty(value) || value.Length < 3)
        {
            return null;
        }

        // TypeFromId falls back to Account for unknown prefixes. Keep that
        // fallback from treating an unrecognized id as a real Account.
        var prefix = value.Substring(0, 3);
        var type = id.getSObjectType();
        var typeName = type?.getDescribe()?.getName();
        if (string.Equals(typeName, "Account", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(prefix, "001", StringComparison.Ordinal))
        {
            return null;
        }

        return typeName;
    }

    private static int CountBillableMassRecipients(MassEmailMessage message)
    {
        var count = 0;
        var targets = message?.getTargetObjectIds() ?? new List<ID>();
        foreach (var target in targets)
        {
            if (!IsInternalUserRecipient(target))
            {
                count++;
            }
        }

        return count;
    }

    private static bool IsInternalUserRecipient(ID id)
    {
        if (id == null)
        {
            return false;
        }

        var record = LoadRecord(id);
        if (record != null)
        {
            return string.Equals(record.ApiName, "User", StringComparison.OrdinalIgnoreCase);
        }

        var value = id.ToString();
        return !string.IsNullOrEmpty(value) && value.StartsWith("005", StringComparison.Ordinal);
    }

    private static SendEmailResult MassEmailFailure(string statusCode, string message)
    {
        var error = new SendEmailError
        {
            statusCode = statusCode,
            message = message
        };
        var result = new SendEmailResult { success = false };
        result.errors.add(error);
        return result;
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
            if (IsOptedOutRecipient(LoadRecord(whoId)))
            {
                continue;
            }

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

    private static List<string> CopyBodies(string[] bodies)
    {
        var copy = new List<string>();
        if (bodies != null)
        {
            foreach (var body in bodies)
            {
                copy.add(body);
            }
        }

        return copy;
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
        var value = record?.Peek(fieldName);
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
            return record.Peek("Name") ?? record.Id;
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
                return currentRecord.Peek(parts[i]);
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
