@IsTest
private class CoverageWide9MTest {
    static String error(Integer which) {
        Blob key = Crypto.generateAesKey(128);
        try {
            switch on which {
                when 0 { EncodingUtil.urlDecode('a%4z', 'UTF-8'); }
                when 1 { EncodingUtil.urlDecode('a%', 'UTF-8'); }
                when 2 { EncodingUtil.urlEncode('a', 'nope'); }
                when 3 { EncodingUtil.base64Decode('Y!Q='); }
                when 4 { EncodingUtil.convertToHex(null); }
                when 5 { Crypto.generateMac('nope', key, key); }
                when 6 { Crypto.decrypt('AES128', key, key, Blob.valueOf('abc')); }
                when 7 { Crypto.encryptWithManagedIV('AES256', key, key); }
                when 8 { Crypto.encrypt('AES256-GCM', key, key, key); }
                when 9 { Crypto.sign('RSA-SHA256', key, key); }
                when 10 { new HttpRequest().setBody(null); }
                when 11 { new HttpRequest().setTimeout(0); }
                when 12 { System.abortJob('abc'); }
                when 13 { Database.executeBatch(null); }
                when 14 { System.hashCode(null); }
                when 15 { Database.rollback(null); }
                when 16 { Database.getCursor('SELECT Id FROM Account').fetch(0, 5); }
                when 17 { Savepoint s = Database.setSavepoint(); Database.releaseSavepoint(s); Database.rollback(s); }
                when 18 { Savepoint s = Database.setSavepoint(); Savepoint t = Database.setSavepoint(); Database.rollback(s); Database.rollback(t); }
                when 19 { Assert.areEqual(1, 1, null); }
            }
        } catch (Exception e) {
            return e.getTypeName() + ': ' + e.getMessage();
        }
        return 'none';
    }

    @IsTest static void errors() {
        List<String> expected = new List<String>{
            'System.StringException: URLDecoder: Illegal hex characters in escape (%) pattern - Error at index 1 in: "4z"',
            'System.StringException: URLDecoder: Incomplete trailing escape (%) pattern',
            'System.StringException: Encoding nope is not supported',
            'System.StringException: Unrecognized base64 character: !',
            'System.NullPointerException: Argument cannot be null.',
            'System.SecurityException: Algorithm nope not available',
            'System.SecurityException: Input length must be multiple of 16 when decrypting with padded cipher',
            'System.InvalidParameterValueException: Invalid private key. Must be 32 bytes.',
            'System.InvalidParameterValueException: Not expecting a customer provided IV for encrypt/decrypt with AES/GCM.',
            'System.SecurityException: Invalid Crypto Key',
            'System.NullPointerException: Argument 1 cannot be null',
            'System.CalloutException: Timeout must be between 1 and 120000',
            'System.StringException: Only CronTrigger IDs and batch, future, and queueable job IDs are supported.',
            'System.NullPointerException: Argument \'batchable\' cannot be null',
            'System.NullPointerException: Argument 1 cannot be null',
            'System.NullPointerException: Argument 1 cannot be null',
            'System.InvalidParameterValueException: Fetch beyond bound detected: 5',
            'System.TypeException: Savepoint does not exist in this context',
            'System.TypeException: Savepoint does not exist in this context',
            'System.NullPointerException: Argument 3 cannot be null'
        };
        for (Integer i = 0; i < expected.size(); i++) Assert.areEqual(expected[i], error(i));
    }

    @IsTest static void values() {
        Assert.areNotEqual('a', 'A');
        System.assertNotEquals('a', 'A');
        Assert.isTrue(System.equals(new List<String>{ 'a' }, new List<String>{ 'a' }));
        Assert.areEqual(1231, System.hashCode(true));
        Assert.areEqual(1073217536, System.hashCode(1.5));
        Assert.areEqual(1583802735, System.hashCode(Date.newInstance(2020, 1, 1)));
        Assert.areEqual(0, new System.Version(1, 2).compareTo(new System.Version(1, 2, 3)));
        Assert.areEqual(-4, new System.Version(1, 2, 1).compareTo(new System.Version(1, 2, 5)));
        Assert.areEqual(System.RoundingMode.UP, System.RoundingMode.values()[0]);
        Assert.areEqual('Database.Batchable', Type.forName('Database', 'Batchable').getName());
        Assert.areEqual('System.HttpRequest', HttpRequest.class.getName());
        Assert.areEqual(172800, Cache.Org.MAX_TTL_SECS);
        Assert.isFalse(System.isFunctionCallback());
        Assert.areEqual('(GMT+00:00) Greenwich Mean Time (GMT)', TimeZone.getTimeZone('GMT').getDisplayName());
        Assert.areEqual('a+b', EncodingUtil.urlEncode('a b', 'utf8'));
    }

    @IsTest static void cryptoAndHttp() {
        Blob key = EncodingUtil.convertFromHex('00'.repeat(32));
        Assert.areEqual('hello', Crypto.decryptWithManagedIV('AES256-GCM', key, EncodingUtil.convertFromHex('0ce2a76eee1e89e3a0674ae47c27a0a3c458ee2cfe43bd471a9effbcd60a8db5c290')).toString());
        Blob sealed = Crypto.encryptWithManagedIV('AES256-GCM', key, Blob.valueOf('hello'));
        Assert.areEqual(34, sealed.size());
        Assert.areEqual('hello', Crypto.decryptWithManagedIV('AES256-GCM', key, sealed).toString());
        Assert.areEqual('x', Crypto.decryptWithManagedIV('AES256-CBC', key, Crypto.encryptWithManagedIV('AES256-CBC', key, Blob.valueOf('x'))).toString());
        Assert.isNull(new HttpRequest().getBodyAsBlob());
        HttpResponse res = new HttpResponse();
        Assert.isNull(res.getBodyAsBlob());
        res.setBodyAsBlob(EncodingUtil.convertFromHex('ff00'));
        Assert.areEqual('ff00', EncodingUtil.convertToHex(res.getBodyAsBlob()));
    }

    @IsTest static void pages() {
        Assert.areEqual('System.PageReference[null]', String.valueOf(ApexPages.currentPage()));
        Assert.areEqual('/x?a=1&b=2', new PageReference('/x?b=2&a=1&a=4&c').getUrl());
        Assert.areEqual('/x', new PageReference('/x?a=%zz&b=1').getUrl());
        ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, 's'));
        ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.INFO, 's'));
        Assert.areEqual(1, ApexPages.getMessages().size());
        Assert.areEqual(ApexPages.Severity.FATAL, ApexPages.Severity.values()[0]);
        ApexPages.StandardSetController c = new ApexPages.StandardSetController(new List<Account>{ new Account(Name = 'a'), new Account(Name = 'b') });
        c.setPageSize(1);
        c.setPageNumber(2);
        c.setPageNumber(9);
        Assert.areEqual(1, c.getPageNumber());
        Assert.isTrue(c.getCompleteResult());
        Assert.areEqual('/home/home.jsp', c.cancel().getUrl());
        Assert.isTrue(new ApexPages.StandardController(new Account()).cancel().getRedirect());
    }

    @IsTest static void data() {
        try {
            insert new List<Contact>{ new Contact(), new Contact() };
            Assert.fail();
        } catch (DmlException e) {
            Assert.isNull(e.getDmlFields(0));
        }
        Account a = new Account(Name = 'a');
        insert a;
        Test.startTest();
        String message;
        try { Test.setCreatedDate(a.Id, Datetime.now()); } catch (NoAccessException e) { message = e.getMessage(); }
        Test.stopTest();
        Assert.areEqual('Use Test.setCreatedDate() only before Test.startTest().', message);
    }

    @IsTest
    static void textOfValues() {
        Account a;
        Assert.areEqual('false', String.valueOf(a != null));
        Assert.areEqual('true,false', String.join(new List<Boolean>{true, false}, ','));
        Assert.areEqual('1.0,2.5', String.join(new List<Double>{1.0, 2.5}, ','));
        Assert.areEqual('Thu Jan 02 00:00:00 GMT 2020', String.join(new List<Date>{Date.newInstance(2020, 1, 2)}, ','));
    }

    @IsTest
    static void locatorAndLinkRules() {
        Account a = new Account(Name = 'Locator');
        insert a;
        String message;
        try { Database.getQueryLocator([SELECT Id FROM Account]).iterator().next().get('Phone'); } catch (SObjectException e) { message = e.getMessage(); }
        Assert.areEqual('SObject row was retrieved via SOQL without querying the requested field: Account.Phone', message);
        message = null;
        try { Database.getQueryLocator('SELECT Id FROM Account').iterator().next().get('Phone'); } catch (SObjectException e) { message = e.getMessage(); }
        Assert.areEqual('SObject row was retrieved via SOQL without querying the requested field: Account.Phone', message);
        Database.SaveResult r = Database.insert(new ContentDocumentLink(LinkedEntityId = a.Id), false);
        Assert.areEqual('Required fields are missing: [ContentDocumentId]', r.getErrors()[0].getMessage());
    }
}
