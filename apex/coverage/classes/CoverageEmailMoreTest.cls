@IsTest
private class CoverageEmailMoreTest {
    @IsTest
    static void unsetEmailUsesDocumentedDefaults() {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        Assert.isFalse(mail.getBccSender(), 'bcc sender defaults to false');
        Assert.areEqual('Normal', mail.getEmailPriority(), 'priority defaults to Normal');
        Assert.isNull(mail.getReferences(), 'references unset');
        Assert.isNull(mail.getTemplateId(), 'template id unset');
        Assert.isNull(mail.getTemplateName(), 'template name unset');
        Assert.isTrue(mail.getDocumentAttachments().isEmpty(), 'no document attachments');
        Assert.isNull(mail.getEntityAttachments(), 'no entity attachments');
        Assert.areEqual('SEND', mail.getOptOutPolicy(), 'opt out policy defaults to SEND');
        Assert.isFalse(mail.getTreatBodiesAsTemplate(), 'treat bodies as template defaults to false');
        Assert.isTrue(mail.getTreatTargetObjectAsRecipient(), 'treat target as recipient defaults to true');
        Assert.isTrue(mail.getUseSignature(), 'use signature remains the documented default');
        Assert.isNull(mail.getOrgWideEmailAddressId(), 'org-wide address id stays available');
    }

    @IsTest
    static void moreEmailFieldsRoundTripThroughSend() {
        EmailTemplate template = new EmailTemplate(FolderId = UserInfo.getUserId(), Name = 'More', DeveloperName = 'More_T', Subject = 's', Body = 'b');
        insert template;
        Id templateId = template.Id;
        Id documentId = '015000000000001';
        ContentVersion contentVersionIdFile = new ContentVersion(Title = 'contentVersionId', PathOnClient = 'contentVersionId.txt', VersionData = Blob.valueOf('x'));
        insert contentVersionIdFile;
        Id contentVersionId = contentVersionIdFile.Id;
        ContentVersion attachmentIdFile = new ContentVersion(Title = 'attachmentId', PathOnClient = 'attachmentId.txt', VersionData = Blob.valueOf('x'));
        insert attachmentIdFile;
        Id attachmentId = attachmentIdFile.Id;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(new String[] { 'more@example.com' });
        mail.setSubject('Coverage more');
        mail.setPlainTextBody('More body');
        mail.setBccSender(true);
        mail.setEmailPriority('Highest');
        mail.setReferences('<thread@example.com>');
        mail.setTemplateId(templateId);
        mail.setTemplateName('Coverage Template');
        mail.setDocumentAttachments(new Id[] { documentId });
        mail.setEntityAttachments(new List<String>{ String.valueOf(contentVersionId), String.valueOf(attachmentId) });
        mail.setOptOutPolicy('FILTER');
        mail.setTreatBodiesAsTemplate(true);
        mail.setTreatTargetObjectAsRecipient(false);
        mail.setUseSignature(false);

        Assert.isTrue(mail.getBccSender(), 'bcc sender before send');
        Assert.areEqual('Highest', mail.getEmailPriority(), 'priority before send');
        Assert.areEqual('<thread@example.com>', mail.getReferences(), 'references before send');
        Assert.areEqual(templateId, mail.getTemplateId(), 'template id before send');
        Assert.areEqual('Coverage Template', mail.getTemplateName(), 'template name before send');
        Assert.areEqual(1, mail.getDocumentAttachments().size(), 'document count before send');
        Assert.areEqual(documentId, mail.getDocumentAttachments()[0], 'document id before send');
        Assert.areEqual(2, mail.getEntityAttachments().size(), 'entity count before send');
        Assert.areEqual(String.valueOf(contentVersionId), mail.getEntityAttachments()[0], 'content version before send');
        Assert.areEqual(String.valueOf(attachmentId), mail.getEntityAttachments()[1], 'attachment before send');
        Assert.areEqual('FILTER', mail.getOptOutPolicy(), 'opt out before send');
        Assert.isTrue(mail.getTreatBodiesAsTemplate(), 'treat bodies before send');
        Assert.isFalse(mail.getTreatTargetObjectAsRecipient(), 'treat target before send');
        Assert.isFalse(mail.getUseSignature(), 'use signature before send');

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'send succeeded');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'one email captured');

        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.isTrue(captured.getBccSender(), 'captured bcc sender');
        Assert.areEqual('Highest', captured.getEmailPriority(), 'captured priority');
        Assert.areEqual('<thread@example.com>', captured.getReferences(), 'captured references');
        Assert.areEqual(templateId, captured.getTemplateId(), 'captured template id');
        Assert.areEqual('Coverage Template', captured.getTemplateName(), 'captured template name');
        Assert.areEqual(documentId, captured.getDocumentAttachments()[0], 'captured document id');
        Assert.areEqual(String.valueOf(contentVersionId), captured.getEntityAttachments()[0], 'captured content version');
        Assert.areEqual(String.valueOf(attachmentId), captured.getEntityAttachments()[1], 'captured attachment');
        Assert.areEqual('FILTER', captured.getOptOutPolicy(), 'captured opt out policy');
        Assert.isTrue(captured.getTreatBodiesAsTemplate(), 'captured treat bodies');
        Assert.isFalse(captured.getTreatTargetObjectAsRecipient(), 'captured treat target');
        Assert.isFalse(captured.getUseSignature(), 'captured use signature');
    }

    @IsTest
    static void attachmentListsAcceptArraysAndKeepCapture() {
        Id firstDocument = '015000000000002';
        Id secondDocument = '015000000000003';
        ContentVersion entityIdFile = new ContentVersion(Title = 'entityId', PathOnClient = 'entityId.txt', VersionData = Blob.valueOf('x'));
        insert entityIdFile;
        Id entityId = entityIdFile.Id;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(new String[] { 'lists@example.com' });
        mail.setSubject('Attachment lists');
        mail.setPlainTextBody('Lists');
        mail.setDocumentAttachments(new List<Id>{ firstDocument, secondDocument });
        mail.setEntityAttachments(new String[] { String.valueOf(entityId) });
        mail.setEmailPriority('Low');
        mail.setOptOutPolicy('REJECT');
        mail.setBccSender(false);
        mail.setTreatBodiesAsTemplate(false);
        mail.setTreatTargetObjectAsRecipient(true);

        List<Messaging.SingleEmailMessage> messages = new List<Messaging.SingleEmailMessage>{ mail };
        Messaging.SendEmailResult[] results = Messaging.sendEmail(messages, true);
        Assert.isTrue(results[0].isSuccess(), 'list send succeeded');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'list send captured');

        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual(2, captured.getDocumentAttachments().size(), 'captured document count');
        Assert.areEqual(firstDocument, captured.getDocumentAttachments()[0], 'captured first document');
        Assert.areEqual(secondDocument, captured.getDocumentAttachments()[1], 'captured second document');
        Assert.areEqual(1, captured.getEntityAttachments().size(), 'captured entity count');
        Assert.areEqual(String.valueOf(entityId), captured.getEntityAttachments()[0], 'captured entity id');
        Assert.areEqual('Low', captured.getEmailPriority(), 'captured low priority');
        Assert.areEqual('REJECT', captured.getOptOutPolicy(), 'captured reject policy');
        Assert.isFalse(captured.getBccSender(), 'bcc sender remains false');
        Assert.isFalse(captured.getTreatBodiesAsTemplate(), 'treat bodies remains false');
        Assert.isTrue(captured.getTreatTargetObjectAsRecipient(), 'treat target remains true');
    }
}
