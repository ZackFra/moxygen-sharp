@IsTest
private class CoverageEmailMassLimitTest {

    @IsTest
    static void massEmailAllowsDocumentedTargetIdMaximum() {
        Messaging.MassEmailMessage mail = massMail(contactIds(250));
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.MassEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), '250 target ids stay within the documented mass email maximum');
        Assert.areEqual(1, Messaging.sentMassEmails().size(), 'mass message at the 250 id maximum is captured');
        Assert.areEqual(250, Messaging.sentEmails().size(), 'each listed target id is sent');
    }

    @IsTest
    static void massEmailRejectsMoreThanDocumentedTargetIds() {
        Messaging.MassEmailMessage mail = massMail(contactIds(251));

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.MassEmailMessage[] { mail });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('Too many target object ids'), 'default allOrNothing throws the target id limit');
        }

        Assert.isTrue(thrown, '251 target ids throw EmailException');
        Assert.areEqual(0, Messaging.sentMassEmails().size(), 'over-limit mass email is not captured');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'over-limit mass email is not sent');
    }

    @IsTest
    static void massEmailAllOrNothingFalseReturnsTargetIdLimitError() {
        Messaging.MassEmailMessage allowed = massMail(contactIds(1));
        Messaging.MassEmailMessage overLimit = massMail(contactIds(251));

        Messaging.SendEmailResult[] results = Messaging.sendEmail(
            new Messaging.MassEmailMessage[] { allowed, overLimit },
            false
        );
        Assert.isTrue(results[0].isSuccess(), 'mass email within the 250 id maximum still sends');
        Assert.isFalse(results[1].isSuccess(), 'mass email over 250 ids fails');
        Assert.areEqual('LIMIT_EXCEEDED', results[1].getErrors()[0].getStatusCode(), 'target id limit status');
        Assert.isTrue(
            results[1].getErrors()[0].getMessage().contains('Too many target object ids'),
            'target id limit message'
        );
        Assert.areEqual(1, Messaging.sentMassEmails().size(), 'only the allowed mass message is captured');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'only the allowed recipient is sent');
    }

    @IsTest
    static void massEmailDuplicateTargetIdsCountTowardLimits() {
        Id duplicateId = '003000000000099';
        List<Id> duplicates = new List<Id>();
        for (Integer i = 0; i < 250; i++) {
            duplicates.add(duplicateId);
        }

        Messaging.MassEmailMessage mail = massMail(duplicates);
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.MassEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), '250 duplicate ids stay within the per-email maximum');
        Assert.areEqual(250, Messaging.sentEmails().size(), 'duplicate target ids each count as a recipient');
    }

    @IsTest
    static void licensedOrgDailyMassEmailLimitUsesDocumentedDefault() {
        // The runtime has no org edition, so the daily mass-email cap is the
        // documented licensed-org default of 5,000 external recipients.
        sendMassChunks(20, 250);

        Messaging.MassEmailMessage extra = massMail(contactIds(1));
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.MassEmailMessage[] { extra }, false);
        Assert.isFalse(results[0].isSuccess(), 'recipient 5001 exceeds the daily mass email limit');
        Assert.areEqual('MASS_MAIL_LIMIT_EXCEEDED', results[0].getErrors()[0].getStatusCode(), 'daily mass email status');
        Assert.areEqual(20, Messaging.sentMassEmails().size(), 'the first 5000 recipients stay captured');
        Assert.areEqual(5000, Messaging.sentEmails().size(), 'daily mass email stops at 5000 external recipients');
    }

    @IsTest
    static void dailyMassEmailLimitThrowsWhenAllOrNothing() {
        sendMassChunks(20, 250);

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.MassEmailMessage[] { massMail(contactIds(1)) });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(
                error.getMessage().contains('daily mass email limit'),
                'default allOrNothing throws the daily mass email error'
            );
        }

        Assert.isTrue(thrown, 'daily mass email overflow throws EmailException');
        Assert.areEqual(5000, Messaging.sentEmails().size(), 'allOrNothing does not capture the overflowing send');
    }

    @IsTest
    static void internalUserIdsDoNotCountTowardDailyMassEmailLimit() {
        sendMassUserChunks(20, 250);

        Messaging.MassEmailMessage contactMail = massMail(contactIds(1));
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.MassEmailMessage[] { contactMail });
        Assert.isTrue(results[0].isSuccess(), 'user ids do not consume the daily mass email limit');
        Assert.areEqual(21, Messaging.sentMassEmails().size(), 'user mass emails and the later contact mass email are captured');
        Assert.areEqual(5001, Messaging.sentEmails().size(), 'user recipients still send after the daily external cap would have been reached');
    }

    @IsTest
    static void reserveMassEmailCapacityHonorsDailyLimit() {
        Messaging.reserveMassEmailCapacity(5000);

        Boolean thrown = false;
        try {
            sendMassChunks(20, 250);
            Messaging.reserveMassEmailCapacity(1);
        } catch (HandledException error) {
            thrown = true;
            Assert.areEqual(
                'The daily limit for the org would be exceeded by this request',
                error.getMessage(),
                'reserveMassEmailCapacity uses the documented daily-limit error'
            );
        }

        Assert.isTrue(thrown, 'reserving past the daily mass email limit throws HandledException');
    }

    private static void sendMassChunks(Integer chunks, Integer size) {
        // One sendEmail invocation may carry many mass messages. The 10-invocation
        // governor still applies, so 20 chunks of 250 stay in a single call.
        List<Messaging.MassEmailMessage> mails = new List<Messaging.MassEmailMessage>();
        for (Integer chunk = 0; chunk < chunks; chunk++) {
            mails.add(massMail(contactIds(size)));
        }
        Messaging.sendEmail(mails);
    }

    private static void sendMassUserChunks(Integer chunks, Integer size) {
        List<Messaging.MassEmailMessage> mails = new List<Messaging.MassEmailMessage>();
        for (Integer chunk = 0; chunk < chunks; chunk++) {
            mails.add(massMail(userIds(size)));
        }
        Messaging.sendEmail(mails);
    }

    private static Messaging.MassEmailMessage massMail(List<Id> targetIds) {
        Messaging.MassEmailMessage mail = new Messaging.MassEmailMessage();
        if ([SELECT COUNT() FROM EmailTemplate] == 0) {
            EmailTemplate massTemplate = new EmailTemplate(FolderId = UserInfo.getUserId(), Name = 'Mass', DeveloperName = 'Mass_T', Subject = 's', Body = 'b');
            insert massTemplate;
        }
        mail.setTemplateId([SELECT Id FROM EmailTemplate LIMIT 1].Id);
        mail.setTargetObjectIds(targetIds);
        mail.setSaveAsActivity(false);
        mail.setDescription('Mass limit');
        return mail;
    }

    private static List<Id> contactIds(Integer count) {
        return numberedIds('003', count);
    }

    private static List<Id> userIds(Integer count) {
        return numberedIds('005', count);
    }

    private static List<Id> numberedIds(String prefix, Integer count) {
        List<Id> ids = new List<Id>();
        for (Integer i = 1; i <= count; i++) {
            ids.add(prefix + String.valueOf(i).leftPad(12, '0'));
        }
        return ids;
    }
}
