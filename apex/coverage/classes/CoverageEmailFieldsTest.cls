@IsTest
private class CoverageEmailFieldsTest {
    @IsTest
    static void unsetEmailUsesDocumentedDefaults() {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        Assert.isTrue(mail.getSaveAsActivity(), 'save as activity defaults to true');
        Assert.isTrue(mail.getUseSignature(), 'use signature defaults to true');
        Assert.isNull(mail.getToAddresses(), 'no to addresses');
        Assert.isNull(mail.getCcAddresses(), 'no cc addresses');
        Assert.isNull(mail.getBccAddresses(), 'no bcc addresses');
        Assert.isNull(mail.getReplyTo(), 'reply to unset');
        Assert.isNull(mail.getSenderDisplayName(), 'sender display name unset');
        Assert.isNull(mail.getOrgWideEmailAddressId(), 'org-wide address unset');
        Assert.isNull(mail.getWhatId(), 'what id unset');
        Assert.isNull(mail.getCharset(), 'charset unset');
        Assert.isNull(mail.getInReplyTo(), 'in-reply-to unset');
        Assert.isNull(mail.getTargetObjectId(), 'target object unset');
    }

    @IsTest
    static void emailFieldsRoundTripThroughSend() {
        Account account = new Account(Name = 'Email Fields');
        insert account;
        Contact contact = new Contact(Email = 'person1@example.com', LastName = 'Recipient', AccountId = account.Id);
        insert contact;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setSubject('Coverage fields');
        mail.setPlainTextBody('Plain body');
        mail.setHtmlBody('<p>Html body</p>');
        mail.setToAddresses(new String[] { 'to@example.com' });
        mail.setCcAddresses(new String[] { 'cc@example.com', 'cc2@example.com' });
        mail.setBccAddresses(new List<String>{ 'bcc@example.com' });
        mail.setReplyTo('reply@example.com');
        mail.setSenderDisplayName('Coverage Sender');
        Id orgWideId = '0D2000000000001';
        mail.setOrgWideEmailAddressId(orgWideId);
        mail.setTargetObjectId(contact.Id);
        mail.setWhatId(account.Id);
        mail.setSaveAsActivity(false);
        mail.setUseSignature(false);
        mail.setCharset('UTF-8');
        mail.setInReplyTo('<parent@example.com>');

        Messaging.EmailFileAttachment attach = new Messaging.EmailFileAttachment();
        attach.setFileName('note.txt');
        attach.setBody(Blob.valueOf('note'));
        attach.setContentType('text/plain');
        mail.setFileAttachments(new Messaging.EmailFileAttachment[] { attach });

        Assert.areEqual('Coverage fields', mail.getSubject(), 'subject before send');
        Assert.areEqual(2, mail.getCcAddresses().size(), 'cc count before send');
        Assert.areEqual('cc@example.com', mail.getCcAddresses()[0], 'first cc before send');
        Assert.areEqual(1, mail.getBccAddresses().size(), 'bcc count before send');
        Assert.areEqual('bcc@example.com', mail.getBccAddresses()[0], 'bcc before send');
        Assert.areEqual('reply@example.com', mail.getReplyTo(), 'reply to before send');
        Assert.areEqual('Coverage Sender', mail.getSenderDisplayName(), 'sender before send');
        Assert.areEqual(orgWideId, mail.getOrgWideEmailAddressId(), 'org-wide before send');
        Assert.areEqual(contact.Id, mail.getTargetObjectId(), 'target before send');
        Assert.areEqual(account.Id, mail.getWhatId(), 'what id before send');
        Assert.isFalse(mail.getSaveAsActivity(), 'save as activity before send');
        Assert.isFalse(mail.getUseSignature(), 'use signature before send');
        Assert.areEqual('UTF-8', mail.getCharset(), 'charset before send');
        Assert.areEqual('<parent@example.com>', mail.getInReplyTo(), 'in-reply-to before send');

        // An org-wide address cannot be combined with a sender display name.
        mail.setSenderDisplayName(null);
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'send succeeded');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'one email captured');

        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual('Coverage fields', captured.getSubject(), 'captured subject');
        Assert.areEqual('Plain body', captured.getPlainTextBody(), 'captured body');
        Assert.areEqual('<p>Html body</p>', captured.getHtmlBody(), 'captured html');
        Assert.areEqual(1, captured.getToAddresses().size(), 'captured to count');
        Assert.areEqual('to@example.com', captured.getToAddresses()[0], 'captured to');
        Assert.areEqual(2, captured.getCcAddresses().size(), 'captured cc count');
        Assert.areEqual('cc2@example.com', captured.getCcAddresses()[1], 'captured second cc');
        Assert.areEqual('bcc@example.com', captured.getBccAddresses()[0], 'captured bcc');
        Assert.areEqual('reply@example.com', captured.getReplyTo(), 'captured reply to');
        Assert.isNull(captured.getSenderDisplayName(), 'captured sender');
        Assert.areEqual(orgWideId, captured.getOrgWideEmailAddressId(), 'captured org-wide id');
        Assert.areEqual(contact.Id, captured.getTargetObjectId(), 'captured target');
        Assert.areEqual(account.Id, captured.getWhatId(), 'captured what id');
        Assert.isFalse(captured.getSaveAsActivity(), 'captured save as activity');
        Assert.isFalse(captured.getUseSignature(), 'captured use signature');
        Assert.areEqual('UTF-8', captured.getCharset(), 'captured charset');
        Assert.areEqual('<parent@example.com>', captured.getInReplyTo(), 'captured in-reply-to');
        Assert.areEqual('note.txt', captured.getFileAttachments()[0].getFileName(), 'captured attachment name');
        Assert.areEqual('text/plain', captured.getFileAttachments()[0].getContentType(), 'captured attachment type');
    }

    @IsTest
    static void ccAndBccAcceptListAndKeepSendCapture() {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setSubject('List addresses');
        mail.setPlainTextBody('List body');
        mail.setToAddresses(new List<String>{ 'to-list@example.com' });
        mail.setCcAddresses(new List<String>{ 'cc-list@example.com' });
        mail.setBccAddresses(new String[] { 'bcc-array@example.com' });
        mail.setSaveAsActivity(true);
        mail.setUseSignature(true);
        mail.setReplyTo('list-reply@example.com');

        List<Messaging.SingleEmailMessage> messages = new List<Messaging.SingleEmailMessage>{ mail };
        Messaging.SendEmailResult[] results = Messaging.sendEmail(messages, true);
        Assert.isTrue(results[0].isSuccess(), 'list send succeeded');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'list send captured');

        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual('to-list@example.com', captured.getToAddresses()[0], 'list to');
        Assert.areEqual('cc-list@example.com', captured.getCcAddresses()[0], 'list cc');
        Assert.areEqual('bcc-array@example.com', captured.getBccAddresses()[0], 'array bcc');
        Assert.isTrue(captured.getSaveAsActivity(), 'activity remains true');
        Assert.isTrue(captured.getUseSignature(), 'signature remains true');
        Assert.areEqual('list-reply@example.com', captured.getReplyTo(), 'list reply to');
    }
}
