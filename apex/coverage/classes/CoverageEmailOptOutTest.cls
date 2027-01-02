@IsTest
private class CoverageEmailOptOutTest {
    @IsTest
    static void defaultAllOrNothingThrowsAndDoesNotCaptureSuccesses() {
        Contact optedOut = new Contact(Email = 'person101@example.com', LastName = 'Reject Default', HasOptedOutOfEmail = true);
        insert optedOut;

        Messaging.SingleEmailMessage good = plainMail('good@example.com', 'Good');
        Messaging.SingleEmailMessage bad = new Messaging.SingleEmailMessage();
        bad.setTargetObjectId(optedOut.Id);
        bad.setOptOutPolicy('REJECT');
        bad.setSubject('Bad');
        bad.setPlainTextBody('Should fail');
        bad.setSaveAsActivity(true);

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.SingleEmailMessage[] { good, bad });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('opted-out'), 'default allOrNothing throws opt-out error');
        }

        Assert.isTrue(thrown, 'default sendEmail throws EmailException');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'allOrNothing does not capture earlier successes');
        Assert.areEqual(0, [SELECT Id FROM Task WHERE WhoId = :optedOut.Id].size(), 'allOrNothing does not save activity');
    }

    @IsTest
    static void allOrNothingFalseReturnsResultsAndKeepsSuccessfulSends() {
        Contact optedOut = new Contact(Email = 'person102@example.com', LastName = 'Partial', HasOptedOutOfEmail = true);
        insert optedOut;

        Messaging.SingleEmailMessage good = plainMail('partial@example.com', 'Partial good');
        Messaging.SingleEmailMessage bad = new Messaging.SingleEmailMessage();
        bad.setTargetObjectId(optedOut.Id);
        bad.setOptOutPolicy('REJECT');
        bad.setSubject('Partial bad');
        bad.setPlainTextBody('Should fail');
        bad.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(
            new Messaging.SingleEmailMessage[] { good, bad },
            false
        );
        Assert.isTrue(results[0].isSuccess(), 'successful message still sends');
        Assert.isFalse(results[1].isSuccess(), 'failed message returns a result');
        Assert.areEqual('EMAIL_OPTED_OUT', results[1].getErrors()[0].getStatusCode(), 'failed status code');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'only the successful message is captured');
        Assert.areEqual('Partial good', Messaging.sentEmails()[0].getSubject(), 'captured successful subject');
    }

    @IsTest
    static void sendPolicyIgnoresIdRecipientOptOut() {
        Contact contact = new Contact(LastName = 'Send Id', Email = 'send.id@example.com', HasOptedOutOfEmail = true);
        insert contact;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(new String[] { String.valueOf(contact.Id) });
        mail.setSubject('SEND id');
        mail.setPlainTextBody('SEND ignores opt out');
        mail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail }, false);
        Assert.isTrue(results[0].isSuccess(), 'SEND delivers to opted-out id recipient');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'SEND captured id recipient');
        Assert.areEqual(String.valueOf(contact.Id), Messaging.sentEmails()[0].getToAddresses()[0], 'SEND keeps opted-out id');
    }

    @IsTest
    static void rejectChecksToCcAndBccIdRecipients() {
        Contact toContact = new Contact(Email = 'person103@example.com', LastName = 'To Opt', HasOptedOutOfEmail = true);
        Lead ccLead = new Lead(Email = 'person104@example.com', LastName = 'Cc Opt', Company = 'Lead Co', HasOptedOutOfEmail = true);
        Lead bccLead = new Lead(Email = 'person105@example.com', LastName = 'Bcc Opt', Company = 'Lead Co', HasOptedOutOfEmail = true);
        insert toContact;
        insert ccLead;
        insert bccLead;

        Messaging.SingleEmailMessage toMail = plainMail('keep-to@example.com', 'Reject to');
        toMail.setToAddresses(new String[] { 'keep-to@example.com', String.valueOf(toContact.Id) });
        toMail.setOptOutPolicy('REJECT');
        Messaging.SendEmailResult[] toResults = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { toMail }, false);
        Assert.isFalse(toResults[0].isSuccess(), 'REJECT fails for opted-out to id');
        Assert.areEqual(String.valueOf(toContact.Id), toResults[0].getErrors()[0].getTargetObjectId(), 'REJECT to target id');

        Messaging.SingleEmailMessage ccMail = plainMail('keep-cc@example.com', 'Reject cc');
        ccMail.setCcAddresses(new String[] { String.valueOf(ccLead.Id) });
        ccMail.setOptOutPolicy('REJECT');
        Messaging.SendEmailResult[] ccResults = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { ccMail }, false);
        Assert.isFalse(ccResults[0].isSuccess(), 'REJECT fails for opted-out cc id');
        Assert.areEqual(String.valueOf(ccLead.Id), ccResults[0].getErrors()[0].getTargetObjectId(), 'REJECT cc target id');

        Messaging.SingleEmailMessage bccMail = plainMail('keep-bcc@example.com', 'Reject bcc');
        bccMail.setBccAddresses(new String[] { String.valueOf(bccLead.Id) });
        bccMail.setOptOutPolicy('REJECT');
        Messaging.SendEmailResult[] bccResults = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { bccMail }, false);
        Assert.isFalse(bccResults[0].isSuccess(), 'REJECT fails for opted-out bcc lead id');
        Assert.areEqual(String.valueOf(bccLead.Id), bccResults[0].getErrors()[0].getTargetObjectId(), 'REJECT bcc target id');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'REJECT does not capture to, cc, or bcc failures');
    }

    @IsTest
    static void rejectDoesNotTreatUserIdAsEmailOptOut() {
        User recipient = insertUser('useropt', 'user.opt@example.com');

        Messaging.SingleEmailMessage mail = plainMail('keep-user@example.com', 'User recipient');
        mail.setBccAddresses(new String[] { String.valueOf(recipient.Id) });
        mail.setOptOutPolicy('REJECT');
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail }, false);
        Assert.isTrue(results[0].isSuccess(), 'User ids are not Contact or Lead opt-out recipients');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'user id recipient is captured');
    }

    @IsTest
    static void rejectIgnoresPlainEmailAddresses() {
        Contact contact = new Contact(LastName = 'Plain', Email = 'plain.opt@example.com', HasOptedOutOfEmail = true);
        insert contact;

        Messaging.SingleEmailMessage mail = plainMail(contact.Email, 'Plain address');
        mail.setOptOutPolicy('REJECT');
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail }, false);
        Assert.isTrue(results[0].isSuccess(), 'plain email addresses are not checked for opt out');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'plain address send captured');
        Assert.areEqual(contact.Email, Messaging.sentEmails()[0].getToAddresses()[0], 'plain address kept');
    }

    @IsTest
    static void filterRemovesOptedOutIdsAndSendsRemainingRecipients() {
        Contact allowed = new Contact(Email = 'person106@example.com', LastName = 'Allowed', HasOptedOutOfEmail = false);
        Contact optedOut = new Contact(Email = 'person107@example.com', LastName = 'Filtered', HasOptedOutOfEmail = true);
        Lead optedLead = new Lead(Email = 'person108@example.com', LastName = 'Filtered', Company = 'Lead Co', HasOptedOutOfEmail = true);
        insert new List<Contact>{ allowed, optedOut };
        insert optedLead;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(new String[] { String.valueOf(optedOut.Id), String.valueOf(allowed.Id), 'remain@example.com' });
        mail.setCcAddresses(new String[] { String.valueOf(optedLead.Id), 'cc-remain@example.com' });
        mail.setBccAddresses(new String[] { 'bcc-remain@example.com' });
        mail.setOptOutPolicy('FILTER');
        mail.setSubject('Filter remaining');
        mail.setPlainTextBody('Send remaining');
        mail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail }, false);
        Assert.isTrue(results[0].isSuccess(), 'FILTER sends remaining recipients');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'FILTER captured remaining send');

        Messaging.SingleEmailMessage captured = Messaging.sentEmails()[0];
        Assert.areEqual(2, captured.getToAddresses().size(), 'FILTER removed opted-out to id');
        Assert.areEqual(String.valueOf(allowed.Id), captured.getToAddresses()[0], 'FILTER kept allowed contact id');
        Assert.areEqual('remain@example.com', captured.getToAddresses()[1], 'FILTER kept plain to address');
        Assert.areEqual(1, captured.getCcAddresses().size(), 'FILTER removed opted-out cc id');
        Assert.areEqual('cc-remain@example.com', captured.getCcAddresses()[0], 'FILTER kept plain cc address');
        Assert.areEqual('bcc-remain@example.com', captured.getBccAddresses()[0], 'FILTER kept bcc address');
    }

    @IsTest
    static void filterFailsWhenEveryCheckedRecipientIsRemoved() {
        Contact optedOut = new Contact(Email = 'person109@example.com', LastName = 'Only Opt', HasOptedOutOfEmail = true);
        insert optedOut;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(new String[] { String.valueOf(optedOut.Id) });
        mail.setCcAddresses(new String[] { String.valueOf(optedOut.Id) });
        mail.setOptOutPolicy('FILTER');
        mail.setSubject('Filter empty');
        mail.setPlainTextBody('No remaining recipient');
        mail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail }, false);
        Assert.isFalse(results[0].isSuccess(), 'FILTER fails when no recipient remains');
        Assert.areEqual('EMAIL_OPTED_OUT', results[0].getErrors()[0].getStatusCode(), 'FILTER empty status');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'FILTER empty does not capture');
    }

    @IsTest
    static void filterKeepsPlainAddressWhenTargetOptsOut() {
        Contact optedOut = new Contact(Email = 'person110@example.com', LastName = 'Target Filter', HasOptedOutOfEmail = true);
        insert optedOut;

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setTargetObjectId(optedOut.Id);
        mail.setToAddresses(new String[] { 'still-send@example.com' });
        mail.setOptOutPolicy('FILTER');
        mail.setSubject('Filter target');
        mail.setPlainTextBody('Plain remains');
        mail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail }, false);
        Assert.isTrue(results[0].isSuccess(), 'FILTER still sends remaining plain address');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'FILTER remaining plain address captured');
        Assert.areEqual('still-send@example.com', Messaging.sentEmails()[0].getToAddresses()[0], 'remaining plain address');
    }

    @IsTest
    static void massEmailSkipsOptedOutRecipients() {
        Contact allowed = new Contact(Email = 'person111@example.com', FirstName = 'Mass', LastName = 'Allowed', HasOptedOutOfEmail = false);
        Contact optedOut = new Contact(Email = 'person112@example.com', FirstName = 'Mass', LastName = 'Opted', HasOptedOutOfEmail = true);
        insert new List<Contact>{ allowed, optedOut };

        Messaging.MassEmailMessage mail = new Messaging.MassEmailMessage();
        EmailTemplate massTemplate = new EmailTemplate(FolderId = UserInfo.getUserId(), Name = 'Mass', DeveloperName = 'Mass_T', Subject = 's', Body = 'b');
        insert massTemplate;
        mail.setTemplateId(massTemplate.Id);
        mail.setTargetObjectIds(new Id[] { optedOut.Id, allowed.Id });
        mail.setSaveAsActivity(false);
        mail.setDescription('Mass opt out');

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.MassEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'mass email succeeds after filtering opted-out recipients');
        Assert.areEqual(1, Messaging.sentMassEmails().size(), 'mass message captured');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'mass email sent only to remaining recipient');
        Assert.areEqual(allowed.Id, Messaging.sentEmails()[0].getTargetObjectId(), 'mass email kept allowed recipient');
    }

    private static Messaging.SingleEmailMessage plainMail(String address, String subject) {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(new String[] { address });
        mail.setSubject(subject);
        mail.setPlainTextBody(subject + ' body');
        mail.setSaveAsActivity(false);
        return mail;
    }

    private static User insertUser(String alias, String email) {
        User recipient = new User(
            FirstName = 'Coverage',
            LastName = 'Recipient',
            Alias = alias,
            Email = email,
            Username = email,
            TimeZoneSidKey = 'GMT',
            LocaleSidKey = 'en_US',
            EmailEncodingKey = 'UTF-8',
            LanguageLocaleKey = 'en_US',
            ProfileId = UserInfo.getProfileId()
        );
        insert recipient;
        return recipient;
    }
}
