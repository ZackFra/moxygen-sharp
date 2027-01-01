@IsTest
private class CoverageEmailSingleLimitTest {
    @IsTest
    static void singleEmailAllowsDocumentedRecipientMaximum() {
        Messaging.SingleEmailMessage mail = addressedMail(100, 25, 25);
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), '150 recipients across To, Cc, and Bcc stay within the documented maximum');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'email at the 150 recipient maximum is captured');
        Assert.areEqual(100, Messaging.sentEmails()[0].getToAddresses().size(), '100 To addresses kept');
        Assert.areEqual(25, Messaging.sentEmails()[0].getCcAddresses().size(), '25 Cc addresses kept');
        Assert.areEqual(25, Messaging.sentEmails()[0].getBccAddresses().size(), '25 Bcc addresses kept');
    }

    @IsTest
    static void singleEmailRejectsMoreThanDocumentedRecipients() {
        Messaging.SingleEmailMessage mail = addressedMail(100, 25, 26);

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('Too many recipients'), 'default allOrNothing throws the recipient limit');
        }

        Assert.isTrue(thrown, '151 recipients throw EmailException');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'over-limit single email is not captured');
    }

    @IsTest
    static void singleEmailAllOrNothingFalseReturnsRecipientLimitError() {
        Messaging.SingleEmailMessage allowed = addressedMail(1, 0, 0);
        Messaging.SingleEmailMessage overLimit = addressedMail(100, 25, 26);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(
            new Messaging.SingleEmailMessage[] { allowed, overLimit },
            false
        );
        Assert.isTrue(results[0].isSuccess(), 'single email within 150 recipients still sends');
        Assert.isFalse(results[1].isSuccess(), 'single email over 150 recipients fails');
        Assert.areEqual('LIMIT_EXCEEDED', results[1].getErrors()[0].getStatusCode(), 'recipient limit status');
        Assert.isTrue(
            results[1].getErrors()[0].getMessage().contains('Too many recipients'),
            'recipient limit message'
        );
        Assert.areEqual(1, Messaging.sentEmails().size(), 'only the allowed single email is captured');
    }

    @IsTest
    static void singleEmailDuplicateAddressesCountTowardRecipientLimit() {
        List<String> duplicates = new List<String>();
        for (Integer i = 0; i < 100; i++) {
            duplicates.add('dup@example.com');
        }

        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(duplicates);
        mail.setSubject('Duplicate recipients');
        mail.setPlainTextBody('Duplicates count separately');
        mail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), '100 duplicate To addresses stay within the per-field maximum');
        Assert.areEqual(100, Messaging.sentEmails()[0].getToAddresses().size(), 'duplicate addresses each remain a recipient');
    }

    @IsTest
    static void licensedOrgDailySingleEmailLimitUsesDocumentedDefault() {
        // The runtime has no org edition, so the daily single-email cap is the
        // documented licensed-org default of 5,000 external recipients.
        sendExternalRecipients(5000);

        Messaging.SingleEmailMessage extra = addressedMail(1, 0, 0);
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { extra }, false);
        Assert.isFalse(results[0].isSuccess(), 'recipient 5001 exceeds the daily single email limit');
        Assert.areEqual('SINGLE_EMAIL_LIMIT_EXCEEDED', results[0].getErrors()[0].getStatusCode(), 'daily single email status');
        Assert.areEqual(5000, Messaging.sentEmails().size(), 'the first 5000 recipients stay captured');
    }

    @IsTest
    static void dailySingleEmailLimitThrowsWhenAllOrNothing() {
        sendExternalRecipients(5000);

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.SingleEmailMessage[] { addressedMail(1, 0, 0) });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(
                error.getMessage().contains('daily single email limit'),
                'default allOrNothing throws the daily single email error'
            );
        }

        Assert.isTrue(thrown, 'daily single email overflow throws EmailException');
        Assert.areEqual(5000, Messaging.sentEmails().size(), 'allOrNothing does not capture the overflowing send');
    }

    @IsTest
    static void internalUserTargetIdsDoNotCountTowardDailySingleEmailLimit() {
        sendUserTargetEmails(5000);

        Messaging.SingleEmailMessage contactMail = addressedMail(1, 0, 0);
        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { contactMail });
        Assert.isTrue(results[0].isSuccess(), 'user target ids do not consume the daily single email limit');
        Assert.areEqual(5001, Messaging.sentEmails().size(), 'user-targeted emails still send after the daily external cap would have been reached');
    }

    @IsTest
    static void internalUserEmailAddressesCountTowardDailySingleEmailLimit() {
        sendExternalRecipients(5000);

        Messaging.SingleEmailMessage userMail = new Messaging.SingleEmailMessage();
        userMail.setToAddresses(new String[] { 'internal.user@example.com' });
        userMail.setSubject('Internal address');
        userMail.setPlainTextBody('User emails in setToAddresses count');
        userMail.setSaveAsActivity(false);

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { userMail }, false);
        Assert.isFalse(results[0].isSuccess(), 'an internal user email address in setToAddresses counts toward the daily limit');
        Assert.areEqual('SINGLE_EMAIL_LIMIT_EXCEEDED', results[0].getErrors()[0].getStatusCode(), 'to-address daily status');
    }

    @IsTest
    static void reserveSingleEmailCapacityHonorsDailyLimit() {
        Messaging.reserveSingleEmailCapacity(5000);

        Boolean thrown = false;
        try {
            sendExternalRecipients(5000);
            Messaging.reserveSingleEmailCapacity(1);
        } catch (HandledException error) {
            thrown = true;
            Assert.areEqual(
                'The daily limit for the org would be exceeded by this request.',
                error.getMessage(),
                'reserveSingleEmailCapacity uses the documented daily-limit error'
            );
        }

        Assert.isTrue(thrown, 'reserving past the daily single email limit throws HandledException');
    }

    @IsTest
    static void reserveSingleEmailCapacityRejectsNegativeAmounts() {
        Boolean thrown = false;
        try {
            Messaging.reserveSingleEmailCapacity(-1);
        } catch (IllegalArgumentException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('zero or greater'), 'negative reserve is rejected');
        }

        Assert.isTrue(thrown, 'negative reserveSingleEmailCapacity does not succeed');
    }

    @IsTest
    static void eleventhSendEmailInvocationThrowsLimitException() {
        for (Integer i = 0; i < Limits.getLimitEmailInvocations(); i++) {
            Messaging.sendEmail(new Messaging.SingleEmailMessage[] { addressedMail(1, 0, 0) });
        }
        Assert.areEqual(Limits.getLimitEmailInvocations(), Limits.getEmailInvocations(), 'ten sendEmail calls stay within the transaction limit');

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.SingleEmailMessage[] { addressedMail(1, 0, 0) });
        } catch (LimitException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('Email Invocations'), 'eleventh sendEmail throws the invocation limit');
        }

        Assert.isTrue(thrown, 'eleventh sendEmail invocation throws LimitException');
        Assert.areEqual(10, Messaging.sentEmails().size(), 'the eleventh invocation does not capture another email');
    }

    private static void sendExternalRecipients(Integer total) {
        // Stay well under the 10 sendEmail invocations per transaction while
        // reaching the 5,000 daily external-recipient cap.
        List<Messaging.SingleEmailMessage> mails = new List<Messaging.SingleEmailMessage>();
        for (Integer i = 0; i < total; i++) {
            mails.add(addressedMail(1, 0, 0));
        }
        Messaging.sendEmail(mails);
    }

    private static void sendUserTargetEmails(Integer total) {
        List<Messaging.SingleEmailMessage> mails = new List<Messaging.SingleEmailMessage>();
        for (Integer i = 1; i <= total; i++) {
            Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
            mail.setTargetObjectId(numberedId('005', i));
            mail.setTreatTargetObjectAsRecipient(true);
            mail.setSubject('User target');
            mail.setPlainTextBody('Internal user id');
            mail.setSaveAsActivity(false);
            mails.add(mail);
        }
        Messaging.sendEmail(mails);
    }

    private static Messaging.SingleEmailMessage addressedMail(Integer toCount, Integer ccCount, Integer bccCount) {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(numberedAddresses('to', toCount));
        if (ccCount > 0) {
            mail.setCcAddresses(numberedAddresses('cc', ccCount));
        }
        if (bccCount > 0) {
            mail.setBccAddresses(numberedAddresses('bcc', bccCount));
        }
        mail.setSubject('Single limit');
        mail.setPlainTextBody('Single email limit coverage');
        mail.setSaveAsActivity(false);
        return mail;
    }

    private static List<String> numberedAddresses(String prefix, Integer count) {
        List<String> addresses = new List<String>();
        for (Integer i = 1; i <= count; i++) {
            addresses.add(prefix + i + '@example.com');
        }
        return addresses;
    }

    private static String numberedId(String prefix, Integer value) {
        return prefix + String.valueOf(value).leftPad(12, '0');
    }
}
