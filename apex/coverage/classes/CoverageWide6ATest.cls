@IsTest
private class CoverageWide6ATest {
    enum Stage { OPEN, DONE }
    static Integer ran = 0;

    class Named { String name; String name() { return 'n'; } }
    class Info { String label = 'site'; }

    class FakeFailure implements EventBus.FailureResult {
        public List<String> getEventUuids() { return new List<String>{ 'u1' }; }
    }
    class Callback implements EventBus.EventPublishSuccessCallback {
        public void onSuccess(EventBus.SuccessResult result) { }
    }

    @future
    static void later(String jobId) { ran += jobId.length(); }

    static String stageName(Stage s) { return s?.name(); }

    @IsTest
    static void languageForms() {
        Assert.areEqual('n', new Named().name());
        Assert.areEqual('DONE', stageName(Stage.DONE));
        Assert.isNull(stageName(null));
        Object boxed = Stage.OPEN;
        Assert.areEqual('OPEN', ((Stage) boxed)?.name());
        List<String> findings = new List<String>{ 'a', 'b' };
        Assert.areEqual('b', findings[findings.size() - 1]);
        Info site = new Info();
        Assert.areEqual('site', site.label);
        Test.startTest();
        later('abc');
        Test.stopTest();
        Assert.areEqual(3, ran);
    }

    @IsTest
    static void platformApis() {
        EventBus.FailureResult f = new FakeFailure();
        Assert.areEqual('u1', f.getEventUuids()[0]);
        List<CoverageEvent__e> events = new List<CoverageEvent__e>{ new CoverageEvent__e(Message__c = 'x') };
        Assert.isTrue(EventBus.publishWithAccessLevel(events, new Callback(), AccessLevel.SYSTEM_MODE)[0].isSuccess());

        Test.enqueueBatchJobs(8);
        List<Id> q = Test.getFlexQueueOrder();
        Assert.areEqual(3, q.size());
        Assert.isTrue(System.FlexQueue.moveJobToFront(q[2]));
        Assert.areEqual(q[2], Test.getFlexQueueOrder()[0]);
        Assert.isTrue(FlexQueue.moveAfterJob(q[2], q[0]));
        Assert.areEqual(q[2], Test.getFlexQueueOrder()[1]);
        Assert.isTrue(FlexQueue.moveBeforeJob(q[1], q[0]));
        Assert.areEqual(q[1], Test.getFlexQueueOrder()[0]);
        Assert.isTrue(FlexQueue.moveJobToEnd(q[1]));
        Assert.areEqual(q[1], Test.getFlexQueueOrder()[2]);

        try {
            new aiplatform.ModelsAPI().createGenerations(new aiplatform.ModelsAPI.createGenerations_Request());
            Assert.fail('expected an exception');
        } catch (aiplatform.ModelsAPI.createGenerations_ResponseException e) {
            Assert.areEqual(503, e.responseCode);
        }
        aiplatform.ModelsAPI_GenerationResponse g = new aiplatform.ModelsAPI_GenerationResponse();
        g.generation = new aiplatform.ModelsAPI_GenerationDetails();
        g.generation.generatedText = 'hi';
        Assert.areEqual('hi', g?.generation?.generatedText);
    }

    @IsTest
    static void dataRules() {
        Account quoted = (Account) JSON.deserialize('{"CreatedDate":"1702672841"}', Account.class);
        Assert.areEqual(1702672841L, quoted.CreatedDate.getTime());
        Account bare = (Account) JSON.deserialize('{"CreatedDate":1702672841}', Account.class);
        Assert.areEqual(1702672841L, bare.CreatedDate.getTime());

        Blob sig = Crypto.sign('rsa-sha256', Blob.valueOf('x'), EncodingUtil.base64Decode('MIICWwIBAAKBgQDNGsbnrn7YmAJxUShB7O0wPVTNOPIaVBrNMd3z1i4kbUvGRZFPJgKtNMahBHjoM7m1PP8IT7h8YEvCrhrEykV91kh93E2kKSAh0PuMiCXZUPxwTXFGzzhj30HaF2la7RUinteAMsdo0VSis8UxZFZpbPcMEB3hSyKC+aikT3oHbwIDAQABAoGAEx8x+Buem9bgM2xbknniSyMMqu1qNOYucX76sGcBekfuTpfhyj1C9p76/bwLAasA31LGfCHik0XvCkFtIXeyLrRrnxooOQT4a3Hq6u/FvPvUD501Lnfe1/2ko6CWqL0twcld5pu3cBhAUcZdeoBvbQbI7/fZhThGq4mqzabT1qECQQDwH96t51Xs+WI3zGfDvimKfoIHvaSO9qK6tk4VHdkGJEq8NNsY09CL+ixQbG6PMtKEs42yMot+masjOWgJsooJAkEA2qoxKjzxwb9TUYXBBRFtgpKRdK2yoZL1qcGK87PHdeC2vQYHfsHpO106BofnCVj9ojX4go9dbtqjCAcwIzFDtwJAaxf7q5nqU7dh27r5aG6ufksv2R32f6B2MUnPh1F5kmirQEdelDMb5uIb036YzJsBExg1kQ1D86G7lwkqYnDTaQJADLtsMXFrAkUJrO2E1660Ga4/GfQjOpU8CK5kUNxe+NYkzczUEuVnlzVOc6LmKP0th4xs8+01G4dPhuAkRWhQ8QJARg1bsR5maQyBk+xxzKB9meld6F58VhtOsEOD+WyOPtW2vnBMQzmQNN1ME35vGQtFHQFcvR/Yhs47Hte5MqkEVw=='));
        Assert.areEqual(128, sig.size());

        Account a = new Account(Name = 'G', StdRegions__c = 'WEST;EAST');
        insert a;
        String reversed = 'EAST;WEST';
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE StdRegions__c = :reversed]);
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE StdRegions__c != :reversed]);

        Lead l = new Lead(LastName = 'a', Company = 'b');
        insert l;
        l.OwnerId = a.Id;
        Database.SaveResult r = Database.update(l, false);
        Assert.isFalse(r.isSuccess());
        Assert.areEqual(StatusCode.FIELD_INTEGRITY_EXCEPTION, r.getErrors()[0].getStatusCode());

        SObject rec = (SObject) new Account(Site = a.Id);
        Assert.areEqual(a.Id, (Id) rec?.get('Site'));
        AsyncApexJob job = (AsyncApexJob) JSON.deserialize('{"Id":"707000000000001","ApexClass":{"Name":"X"}}', AsyncApexJob.class);
        Assert.areEqual('X', job?.ApexClass?.Name);
        Contact kid = (Contact) JSON.deserialize('{"Account":{"Name":"P"}}', Contact.class);
        Assert.areEqual('P', kid.Account.Name);

        SObject u = new User();
        u.put(User.FirstName, 'a');
        try {
            u.put(Account.Name, 'a');
            Assert.fail('expected an exception');
        } catch (SObjectException e) {
            Assert.areEqual('Account.Name does not belong to SObject type User', e.getMessage());
        }
        try {
            u.put('LastName', 12);
            Assert.fail('expected an exception');
        } catch (SObjectException e) {
            Assert.areEqual('Illegal assignment from Integer to String', e.getMessage());
        }
    }
}
