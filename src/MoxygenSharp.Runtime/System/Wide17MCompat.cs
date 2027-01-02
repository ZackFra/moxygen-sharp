using global::System.Text.RegularExpressions;
using Seq = System.Collections.Generic;

namespace Apex.System;

public partial class Blob
{
    internal string Shown => "Blob[" + data.Length + "]";
    internal string JavaText => "core.filemanager.ByteBlobValue@" + GetHashCode().ToString("x");
}

public class EmailTemplateRenderException : Exception
{
    public EmailTemplateRenderException() { }
    public EmailTemplateRenderException(string message) : base(message) { }
    public EmailTemplateRenderException(global::System.Exception inner) : base(inner) { }
    public EmailTemplateRenderException(string message, global::System.Exception inner) : base(message, inner) { }
}

public partial class EmailException
{
    private readonly Seq.List<(int Index, Database.Error Error)> rows = new();

    internal static EmailException For(List<Messaging.SendEmailResult> results)
    {
        var failed = Enumerable.Range(0, results.Count).Where(i => !results[i].isSuccess()).ToList();
        var first = results[failed[0]].getErrors()[0];
        var e = new EmailException($"SendEmail failed. First exception on row {failed[0]}; first error: {first.getStatusCode()}, {first.getMessage()}: [{string.Join(", ", first.getFields())}]");
        foreach (var i in failed) e.rows.Add((i, results[i].getErrors()[0]));
        return e;
    }

    private (int Index, Database.Error Error) Row(int i)
    {
        if (rows.Count == 0) throw new TypeException("Procedure is only valid for System.DmlException and System.MailException");
        if (i < 0 || i >= rows.Count) throw new ListException("List index out of bounds: " + i);
        return rows[i];
    }

    public override int getNumDml() => rows.Count > 0 ? rows.Count : base.getNumDml();
    public override string getDmlMessage(int i) => Row(i).Error.getMessage();
    public override string getDmlType(int i) => Row(i).Error.getStatusCode();
    public override string getDmlStatusCode(int i) => Row(i).Error.getStatusCode();
    public override List<string> getDmlFieldNames(int i) => Row(i).Error.getFields();
    public override int getDmlIndex(int i) => Row(i).Index;
    public override string getDmlId(int i) { Row(i); return null; }
}

public static partial class FormulaRuntime
{
    internal static bool TryMergeFormula(string formula, IReadOnlyList<(string Name, DisplayType Type, object Value, object Prior, bool Changed)> inputs,
        IEnumerable<string> globals, out string text, out bool dividedByZero)
    {
        SformulaHost.Strict = true;
        SformulaHost.DividedByZero = false;
        text = null;
        dividedByZero = false;
        try
        {
            var order = Regex.IsMatch(formula, @"(?i)\bNOW\s*\(") || inputs.Any(i => i.Type == DisplayType.DATETIME)
                ? new[] { DisplayType.STRING, DisplayType.DOUBLE, DisplayType.BOOLEAN, DisplayType.DATETIME, DisplayType.DATE }
                : new[] { DisplayType.STRING, DisplayType.DOUBLE, DisplayType.BOOLEAN, DisplayType.DATE, DisplayType.DATETIME };
            foreach (var type in order)
            {
                object value;
                try { value = EvaluateFlowFormula(formula, type, null, inputs, globals, false); }
                catch (global::System.Exception)
                {
                    if (SformulaHost.DividedByZero) { dividedByZero = true; return false; }
                    continue;
                }
                if (SformulaHost.DividedByZero) { dividedByZero = true; return false; }
                text = value switch
                {
                    null => "",
                    bool flag => flag ? "true" : "false",
                    decimal number => number.ToString("0.############################", global::System.Globalization.CultureInfo.InvariantCulture),
                    Date day => day.format("M/d/yyyy"),
                    Datetime at => at.format("M/d/yyyy, h:mm a", UserInfo.getTimeZone().getID()),
                    _ => Convert.ToString(value, global::System.Globalization.CultureInfo.InvariantCulture)
                };
                return true;
            }
            return false;
        }
        finally { SformulaHost.Strict = SformulaHost.DividedByZero = false; }
    }
}

public partial class Messaging
{
    private const string Atom = @"[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+";
    private const string Label = @"[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?";
    private static readonly Regex AddressShape = new($@"^{Atom}(?:\.{Atom})*@{Label}(?:\.{Label})+\z");
    private static readonly Regex NamedShape = new(@"^[^<>@]*<([^<>]+)>\z");
    private static readonly Regex IdShape = new(@"^[a-zA-Z0-9]{15}([a-zA-Z0-9]{3})?\z");
    private static readonly Regex MergePath = new(@"^(?!(?i:true|false|null)$)\$?[A-Za-z_][\w]*(?:\.[A-Za-z_][\w]*)*(?:\s*,.*)?$");
    private static readonly Regex MergeToken = new(@"""(?:[^""\\]|\\.)*""|'(?:[^'\\]|\\.)*'|(\$?[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)+)");
    private const string NoTemplate = "The email template no longer exists or you no longer have access to it. Select another template.";

    private static bool HasDatabase => CorpusApiRuntime.IsDeletedHandler != null;

    private static string IdText(string value)
    {
        if (value == null) return null;
        if (value.Length == 0) throw new StringException("Invalid id: ");
        return ID.valueOf(value).ToString();
    }

    private static string Choice(string value, string property, params string[] allowed)
    {
        if (value == null) return null;
        return allowed.FirstOrDefault(a => string.Equals(a, value, StringComparison.OrdinalIgnoreCase))
            ?? throw new HandledException(value == "" ? $"Invalid value for property {property}" : $"Invalid value {value} for property {property}");
    }

    private static List<T> Copy<T>(IEnumerable<T> values) => values == null ? null : new List<T>(values);
    private static List<ID> CopyIdTexts(IEnumerable<string> values) => values == null ? null : new List<ID>(values.Select(v => (ID)v));

    private static string Describe(string type, params (string Name, object Value)[] parts) =>
        "Messaging." + type + "[" + string.Concat(parts.Select(p => p.Name + "=" + (p.Value is Blob b ? b.JavaText : ApexText.Format(p.Value)) + ";")) + "]";

    private static SendEmailResult Failure(string code, string message, params string[] fields)
    {
        var result = MassEmailFailure(code, message);
        foreach (var f in fields) result.errors.get(0).AddField(f);
        return result;
    }

    private static void NoNulls<T>(List<T> messages) where T : Email
    {
        for (var i = 0; i < messages.Count; i++)
            if (messages[i] == null) throw new ListException("DML statement found null SObject at position " + i);
    }

    private static bool Named(string address) => NamedShape.Match(address) is { Success: true } m && AddressShape.IsMatch(m.Groups[1].Value.Trim());

    private static bool IsTemplateId(string id) => id.StartsWith("00X", StringComparison.Ordinal);

    private static SendEmailResult CheckSingle(SingleEmailMessage m, int pending)
    {
        var reply = m.getReplyTo()?.Trim();
        if (reply != null && !AddressShape.IsMatch(reply) && !Named(reply))
            return Failure("INVALID_EMAIL_ADDRESS", "Invalid replyTo address: " + m.getReplyTo());

        var target = m.getTargetObjectId();
        var template = m.getTemplateId();
        if (target == null && AddressCount(m.getToAddresses()) + AddressCount(m.getCcAddresses()) + AddressCount(m.getBccAddresses()) == 0)
            return Failure("REQUIRED_FIELD_MISSING", "Add a recipient (To, CC, or BCC) to send an email.");

        var hasBody = m.getPlainTextBody() != null || m.getHtmlBody() != null;
        if (!hasBody && template == null) return Failure("REQUIRED_FIELD_MISSING", "Email body is required.");

        if (Wide24DSender(m) is { } sender) return sender;
        var limit = EvaluateSingleEmailLimits(m, pending);
        if (limit != null) return limit;

        if (template != null)
        {
            if (target == null && !hasBody) return Failure("REQUIRED_FIELD_MISSING", "Missing targetObjectId with template");
            if (!IsTemplateId(template))
                return target == null ? Failure("INVALID_CROSS_REFERENCE_KEY", "Invalid Type Exception") : Failure("INVALID_ID_FIELD", "Invalid template id.");
            if (HasDatabase && LoadRecord(ParseId(template)) == null)
                return target == null ? Failure("INVALID_CROSS_REFERENCE_KEY", "invalid cross reference id") : Failure("TEMPLATE_NOT_FOUND", NoTemplate);
        }

        foreach (var (field, list) in new[] { ("toAddresses", m.getToAddresses()), ("ccAddresses", m.getCcAddresses()), ("bccAddresses", m.getBccAddresses()) })
        {
            if (list == null) continue;
            foreach (var raw in list)
            {
                var a = raw?.Trim() ?? "null";
                if (AddressShape.IsMatch(a)) continue;
                if (Named(a)) return Failure("INVALID_EMAIL_ADDRESS", "One or more email addresses failed validation");
                if (!IdShape.IsMatch(a)) return Failure("INVALID_EMAIL_ADDRESS", "Email address is invalid: " + a, field, a);
                if (!HasDatabase) continue;
                var prefix = a[..3];
                if (prefix == "005" ? !TryParseRecipientId(a, out var u) || !IdsEqual(u, UserInfo.getUserId()) && LoadRecord(u) == null
                    : prefix is not ("003" or "00Q") || MissingRecord(a, prefix) != null)
                    return Failure("INVALID_ID_FIELD", "ID is invalid or you do not have access to the record.", field, a);
            }
        }

        if (target != null && HasDatabase && TryParseRecipientId(target, out var targetId))
        {
            var type = EmailRecordTypeName(targetId);
            if (type != null && !IsMassEmailRecipientType(type) && !type.Contains("__"))
                return Failure("INVALID_TYPE_FOR_OPERATION", $"Only User, Contact, Lead, or Person objects are allowed for targetObjectId: {targetId.to15()}.", "targetObjectId", target);
            if (type == "User" && m.getSaveAsActivity())
                return Failure("INVALID_SAVE_AS_ACTIVITY_FLAG", "saveAsActivity must be false when sending mail to users.", "saveAsActivity", "true");
        }

        var missing = MissingReference(m);
        if (missing != null) return missing;

        if (target != null && HasDatabase && m.getTreatTargetObjectAsRecipient() && LoadCheckedRecipient(target) is { } who &&
            string.IsNullOrEmpty(who.Peek("Email") as string))
            return Failure("INVALID_EMAIL_ADDRESS", "The target object's email address \"null\" is not valid", "targetObjectId", target);

        var org = m.getOrgWideEmailAddressId();
        if (org != null && HasDatabase)
        {
            if (!org.StartsWith("0D2", StringComparison.Ordinal)) return Failure("INVALID_ID_FIELD", "Invalid org-wide email address id.", "orgWideEmailAddress", org[..15]);
        }

        if (m.getFileAttachments() is { } files)
            foreach (var f in files)
            {
                if (f == null) return Failure("REQUIRED_FIELD_MISSING", "File attachment is null.", "fileAttachments");
                if (f.getBody() == null) return Failure("REQUIRED_FIELD_MISSING", "No body supplied for the file attachment.", "fileAttachments");
            }

        if (m.getEntityAttachments() is { } entities && HasDatabase)
            foreach (var id in entities)
            {
                if (id == null || !IdShape.IsMatch(id) || id[..3] is not ("068" or "015"))
                    return Failure("INVALID_ID_FIELD", "The ID provided is not of types ContentVersion or Document.", "entityAttachments", id ?? "null");
                if (MissingRecord(id, "068", "015") != null) return Failure("INVALID_CROSS_REFERENCE_KEY", "invalid cross reference id");
            }
        return null;
    }

    private static SendEmailResult CheckMass(MassEmailMessage m, int pending)
    {
        if (m.getTargetObjectIds() == null)
            return Failure("UNKNOWN_EXCEPTION", "Cannot read the array length because the return value of \"common.api.soap.wsdl.MassEmailMessage.getTargetObjectIds()\" is null");
        var template = m.getTemplateId();
        if (template == null) return Failure("REQUIRED_FIELD_MISSING", "Missing template id.");
        if (Wide24DMass(m) is { } refused) return refused;
        var limit = EvaluateMassEmailLimits(m, pending);
        if (limit != null) return limit;
        if (!IsTemplateId(template)) return Failure("INVALID_ID_FIELD", "Invalid template id.");
        return HasDatabase && LoadRecord(ParseId(template)) == null ? Failure("TEMPLATE_NOT_FOUND", NoTemplate) : null;
    }

    private static ID TemplateId(string text)
    {
        if (text != null && IsTemplateId(text) && TryParseRecipientId(text, out var id)) return id;
        throw new EmailTemplateRenderException($"INVALID_ID_FIELD: The supplied templateId is not a valid EmailTemplate ID: {(text is { Length: 18 } ? text[..15] : text ?? "null")} ");
    }

    private static string GlobalPath(string path, SObject who)
    {
        var root = path.Split('.')[0];
        if (string.Equals(root, "Organization", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(root, "User", StringComparison.OrdinalIgnoreCase) && who?.ApiName != "User") path = "$" + path;
        return FormulaRuntime.IsFlowGlobal(path) ? FormulaRuntime.NormalizeFlowGlobal(path) : null;
    }

    private static (SObject Record, string Type, string Field) MergeSource(string path, SObject who, SObject what)
    {
        var parts = path.Split('.');
        if (parts.Length != 2) return (null, null, null);
        foreach (var r in new[] { who, what })
            if (r != null && string.Equals(r.ApiName, parts[0], StringComparison.OrdinalIgnoreCase)) return (r, r.ApiName, parts[1]);
        return (null, parts[0], parts[1]);
    }

    private static string MergeText(object value, DescribeFieldResult field)
    {
        var us = global::System.Globalization.CultureInfo.GetCultureInfo("en-US");
        switch (value)
        {
            case bool flag: return flag ? "1" : "0";
            case Date day: return day.format("M/d/yyyy");
            case Datetime at: return at.format("M/d/yyyy", UserInfo.getTimeZone().getID());
            case int or long or double or decimal:
                var number = Convert.ToDecimal(value);
                return field?.getType() switch
                {
                    DisplayType.CURRENCY => "$" + global::System.Math.Round(number, field.getScale(), MidpointRounding.AwayFromZero).ToString("N" + field.getScale(), us),
                    DisplayType.PERCENT => number.ToString("#,##0.###", us) + "%",
                    _ => number.ToString("#,##0.######", us)
                };
            default: return FormatMergeValue(value);
        }
    }

    private static string MergeClassic(string content, SObject who, SObject what, RenderEmailTemplateBodyResult result)
    {
        if (string.IsNullOrEmpty(content)) return content ?? "";
        content = content.Replace("{!}", "");
        return MergeFieldPattern.Replace(content, match =>
        {
            var expression = match.Groups[1].Value.Trim();
            if (MergePath.IsMatch(expression))
            {
                var path = expression.Split(',')[0].Trim();
                if (GlobalPath(path, who) is { } global) return Wide24DMerged(FormulaRuntime.FlowGlobal(global), global);
                var (record, type, field) = MergeSource(path, who, what);
                var value = record?.Peek(field);
                return value == null ? "" : value is ID || field.Equals("Id", StringComparison.OrdinalIgnoreCase) ? Wide24DMerged(value, field) : MergeText(value, FormulaRuntime.FlowField(type, field));
            }

            var inputs = new Seq.List<(string, DisplayType, object, object, bool)>();
            var globals = new Seq.List<string>();
            var formula = MergeToken.Replace(expression, t =>
            {
                if (!t.Groups[1].Success) return t.Value;
                if (GlobalPath(t.Value, who) is { } g) { globals.Add(g); return g; }
                var (record, type, field) = MergeSource(t.Value, who, what);
                var kind = type == null ? DisplayType.STRING : FormulaRuntime.FlowField(type, field)?.getType() ?? DisplayType.STRING;
                var name = "moxygenMerge" + inputs.Count;
                var value = record?.Peek(field);
                if (kind == DisplayType.BOOLEAN) value ??= false;
                inputs.Add((name, kind, value, value, false));
                return name;
            });
            if (FormulaRuntime.TryMergeFormula(formula, inputs, globals, out var text, out var zero)) return text ?? "";
            if (zero && result != null)
            {
                result.success = false;
                result.errors ??= new();
                result.errors.add(new RenderEmailTemplateError
                {
                    fieldName = expression, message = $"Field {expression} does not exist. Check spelling.",
                    offset = match.Index + 2, statusCode = "EMAIL_TEMPLATE_MERGEFIELD_ERROR"
                });
            }
            return "";
        });
    }

    public partial class SendEmailResult
    {
        public string toString() => Describe("SendEmailResult", ("getErrors", getErrors()), ("isSuccess", success));
        public override string ToString() => toString();
    }

    public partial class SendEmailError
    {
        public string toString() => Describe("SendEmailError", ("getMessage", getMessage()), ("getStatusCode", getStatusCode()), ("getTargetObjectId", targetObjectId));
        public override string ToString() => toString();
    }

    public partial class RenderEmailTemplateBodyResult
    {
        public string toString() => Describe("RenderEmailTemplateBodyResult", ("getErrors", errors), ("getMergedBody", mergedBody), ("getSuccess", success));
        public override string ToString() => toString();
    }

    public partial class EmailFileAttachment
    {
        public ID getId() => null;
        public string toString() => Describe("EmailFileAttachment", ("getBody", body), ("getContentType", contentType), ("getFileName", fileName), ("getId", null), ("getInline", inline));
        public override string ToString() => toString();
    }

    public partial class SingleEmailMessage
    {
        public string toString() => Describe("SingleEmailMessage",
            ("getBccAddresses", bccAddresses), ("getCcAddresses", ccAddresses), ("getCharset", charset), ("getEntityAttachments", entityAttachments),
            ("getFileAttachments", fileAttachments), ("getHtmlBody", htmlBody), ("getInReplyTo", inReplyTo), ("getOptOutPolicy", optOutPolicy),
            ("getOrgWideEmailAddressId", orgWideEmailAddressId), ("getPlainTextBody", plainTextBody), ("getReferences", references),
            ("getTargetObjectId", targetObjectId), ("getTemplateId", templateId), ("getTemplateName", templateName), ("getToAddresses", toAddresses),
            ("getWhatId", whatId), ("isTreatBodiesAsTemplate", treatBodiesAsTemplate), ("isTreatTargetObjectAsRecipient", treatTargetObjectAsRecipient),
            ("isUserMail", false));
        public override string ToString() => toString();
    }

    public partial class MassEmailMessage
    {
        public string toString() => Describe("MassEmailMessage", ("getDescription", getDescription()), ("getTargetObjectIds", targetObjectIds), ("getTemplateId", templateId), ("getWhatIds", whatIds));
        public override string ToString() => toString();
    }
}
