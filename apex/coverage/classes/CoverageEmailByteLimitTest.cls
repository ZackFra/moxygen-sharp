@IsTest
private class CoverageEmailByteLimitTest {
    @IsTest
    static void singleEmailAllowsDocumentedAddressFieldByteMaximum() {
        Messaging.SingleEmailMessage mail = mailWithAddresses(
            new List<String>{ asciiAddress(4000) },
            new List<String>{ asciiAddress(4000) },
            new List<String>{ asciiAddress(4000) }
        );
        Assert.areEqual(4000, serializedBytes(mail.getToAddresses()), 'toAddresses at the 4000-byte maximum');
        Assert.areEqual(4000, serializedBytes(mail.getCcAddresses()), 'ccAddresses at the 4000-byte maximum');
        Assert.areEqual(4000, serializedBytes(mail.getBccAddresses()), 'bccAddresses at the 4000-byte maximum');

        Messaging.SendEmailResult[] results = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        Assert.isTrue(results[0].isSuccess(), 'each address field at exactly 4000 UTF-8 bytes still sends');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'email at the 4000-byte field maximum is captured');
    }

    @IsTest
    static void singleEmailRejectsToAddressesOverByteMaximum() {
        Messaging.SingleEmailMessage mail = mailWithAddresses(
            new List<String>{ asciiAddress(4001) },
            null,
            null
        );

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('To Address'), 'default allOrNothing throws the toAddresses byte limit');
            Assert.isTrue(error.getMessage().contains('max length=4000'), 'toAddresses byte-limit message');
        }

        Assert.isTrue(thrown, 'toAddresses at 4001 bytes throw EmailException');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'over-limit toAddresses email is not captured');
    }

    @IsTest
    static void singleEmailRejectsCcAddressesOverByteMaximum() {
        Messaging.SingleEmailMessage mail = mailWithAddresses(
            new List<String>{ 'ok@example.com' },
            new List<String>{ asciiAddress(4001) },
            null
        );

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('CC Address'), 'default allOrNothing throws the ccAddresses byte limit');
        }

        Assert.isTrue(thrown, 'ccAddresses at 4001 bytes throw EmailException');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'over-limit ccAddresses email is not captured');
    }

    @IsTest
    static void singleEmailRejectsBccAddressesOverByteMaximum() {
        Messaging.SingleEmailMessage mail = mailWithAddresses(
            new List<String>{ 'ok@example.com' },
            null,
            new List<String>{ asciiAddress(4001) }
        );

        Boolean thrown = false;
        try {
            Messaging.sendEmail(new Messaging.SingleEmailMessage[] { mail });
        } catch (EmailException error) {
            thrown = true;
            Assert.isTrue(error.getMessage().contains('BCC Address'), 'default allOrNothing throws the bccAddresses byte limit');
        }

        Assert.isTrue(thrown, 'bccAddresses at 4001 bytes throw EmailException');
        Assert.areEqual(0, Messaging.sentEmails().size(), 'over-limit bccAddresses email is not captured');
    }

    @IsTest
    static void singleEmailAllOrNothingFalseReturnsAddressByteLimitError() {
        Messaging.SingleEmailMessage allowed = mailWithAddresses(
            new List<String>{ 'ok@example.com' },
            null,
            null
        );
        Messaging.SingleEmailMessage overLimit = mailWithAddresses(
            new List<String>{ asciiAddress(4001) },
            null,
            null
        );

        Messaging.SendEmailResult[] results = Messaging.sendEmail(
            new Messaging.SingleEmailMessage[] { allowed, overLimit },
            false
        );
        Assert.isTrue(results[0].isSuccess(), 'single email within the 4000-byte field maximum still sends');
        Assert.isFalse(results[1].isSuccess(), 'single email over 4000 bytes fails');
        Assert.areEqual('STRING_TOO_LONG', results[1].getErrors()[0].getStatusCode(), 'address byte limit status');
        Assert.isTrue(
            results[1].getErrors()[0].getMessage().contains('To Address'),
            'address byte limit names the failing field'
        );
        Assert.isTrue(
            results[1].getErrors()[0].getMessage().contains('max length=4000'),
            'address byte limit message'
        );
        Assert.areEqual(1, Messaging.sentEmails().size(), 'only the allowed single email is captured');
    }

    @IsTest
    static void serializedAddressListIncludesSeparatorsInByteCount() {
        // EmailMessage stores recipient lists as a semicolon-separated string.
        // Two addresses whose combined UTF-8 size is 3999 bytes become 4000
        // after the ';' separator and stay within the maximum.
        List<String> atMaximum = new List<String>{ asciiAddress(1999), asciiAddress(2000) };
        Assert.areEqual(4000, serializedBytes(atMaximum), 'serialized toAddresses including the separator is 4000 bytes');

        Messaging.SingleEmailMessage allowed = mailWithAddresses(atMaximum, null, null);
        Messaging.SendEmailResult[] allowedResults = Messaging.sendEmail(new Messaging.SingleEmailMessage[] { allowed });
        Assert.isTrue(allowedResults[0].isSuccess(), 'serialized address list of exactly 4000 bytes still sends');

        List<String> overMaximum = new List<String>{ asciiAddress(2000), asciiAddress(2000) };
        Assert.areEqual(4001, serializedBytes(overMaximum), 'serialized toAddresses including the separator is 4001 bytes');

        Messaging.SingleEmailMessage blocked = mailWithAddresses(overMaximum, null, null);
        Messaging.SendEmailResult[] blockedResults = Messaging.sendEmail(
            new Messaging.SingleEmailMessage[] { blocked },
            false
        );
        Assert.isFalse(blockedResults[0].isSuccess(), 'serialized address list of 4001 bytes fails');
        Assert.areEqual('STRING_TOO_LONG', blockedResults[0].getErrors()[0].getStatusCode(), 'separator-inclusive byte status');
        Assert.areEqual(1, Messaging.sentEmails().size(), 'only the 4000-byte serialized list is captured');
    }

    @IsTest
    static void addressFieldsAreLimitedIndependently() {
        Messaging.SingleEmailMessage mail = mailWithAddresses(
            new List<String>{ asciiAddress(4000) },
            new List<String>{ asciiAddress(4001) },
            new List<String>{ asciiAddress(10) }
        );

        Messaging.SendEmailResult[] results = Messaging.sendEmail(
            new Messaging.SingleEmailMessage[] { mail },
            false
        );
        Assert.isFalse(results[0].isSuccess(), 'ccAddresses over 4000 bytes fail even when toAddresses is within the limit');
        Assert.isTrue(
            results[0].getErrors()[0].getMessage().contains('CC Address'),
            'independent field limit names ccAddresses'
        );
        Assert.areEqual(0, Messaging.sentEmails().size(), 'independent field overflow is not captured');
    }

    private static Messaging.SingleEmailMessage mailWithAddresses(
        List<String> toAddresses,
        List<String> ccAddresses,
        List<String> bccAddresses
    ) {
        Messaging.SingleEmailMessage mail = new Messaging.SingleEmailMessage();
        mail.setToAddresses(toAddresses);
        if (ccAddresses != null) {
            mail.setCcAddresses(ccAddresses);
        }
        if (bccAddresses != null) {
            mail.setBccAddresses(bccAddresses);
        }
        mail.setSubject('Address byte limit');
        mail.setPlainTextBody('Single email address field byte limit coverage');
        mail.setSaveAsActivity(false);
        return mail;
    }

    private static String asciiAddress(Integer bytes) {
        String suffix = '@x.com';
        return 'a'.repeat(bytes - suffix.length()) + suffix;
    }

    private static Integer serializedBytes(List<String> addresses) {
        String serialized = '';
        for (Integer i = 0; i < addresses.size(); i++) {
            if (i > 0) {
                serialized += ';';
            }
            serialized += addresses[i];
        }
        return Blob.valueOf(serialized).size();
    }
}
