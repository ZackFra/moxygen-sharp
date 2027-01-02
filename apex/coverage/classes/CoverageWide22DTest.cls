@IsTest
private class CoverageWide22DTest {
    static Wide22D__c row() { return new Wide22D__c(Name = 'a', Req__c = 'r', Num__c = 1); }
    static Wide22D__c saved() { Wide22D__c r = row(); insert r; return r; }
    static String failure(String mode, String phase, Wide22D__c r) {
        Wide22DLog.arm(mode, phase);
        try {
            if (r.Id == null) insert r; else update r;
        } catch (DmlException e) { return e.getDmlMessage(0); }
        return null;
    }
    static User person() {
        User u = new User(LastName = 'W22', Alias = 'w22', Email = 'w22@example.com', Username = 'w22d@example.com', TimeZoneSidKey = 'GMT',
            LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        insert u;
        return u;
    }

    @IsTest static void readOnlyCollections() {
        for (String mode : new List<String>{ 'clear', 'remove', 'sort', 'map' }) {
            String m = failure(mode, 'AFTER_INSERT', row());
            Assert.isTrue(m.contains('Collection is read-only'), m);
        }
        String m = failure('dml', 'AFTER_INSERT', row());
        Assert.isTrue(m.contains('DML statement cannot operate on trigger.new or trigger.old'), m);
    }

    @IsTest static void testBoundariesInsideTriggers() {
        Assert.isTrue(failure('start', 'BEFORE_INSERT', row()).contains('Cannot start testing while executing a trigger'));
        Assert.isTrue(failure('stop', 'BEFORE_INSERT', row()).contains('Testing has not started'));
        Test.startTest();
        Assert.isTrue(failure('stop', 'BEFORE_INSERT', row()).contains('Cannot stop testing while executing a trigger'));
        Test.stopTest();
    }

    @IsTest static void errorsPerField() {
        Wide22DLog.arm('errors', 'BEFORE_INSERT');
        try { insert row(); Assert.fail(); } catch (DmlException e) {
            Assert.areEqual(1, e.getNumDml());
            Assert.areEqual('three', e.getDmlMessage(0));
        }
        Assert.areEqual('P.BEFORE_INSERT1 four two three', Wide22DLog.seen());
        Wide22DLog.arm('errors', 'BEFORE_INSERT');
        Assert.areEqual(3, Database.insert(row(), false).getErrors().size());

        Account a = new Account();
        a.addError('x');
        Assert.areEqual('Database.Error[getFields=();getMessage=x;getStatusCode=FIELD_CUSTOM_VALIDATION_EXCEPTION;]', String.valueOf(a.getErrors()[0]));
        try { a.addError('Nope__c', 'x'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('No field found with name: Nope__c', e.getMessage()); }
        try { a.addError(Contact.Phone, 'x'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('No field found with name: Phone for SObject type Account', e.getMessage()); }
        String blank;
        try { a.addError(blank); Assert.fail(); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); }
    }

    @IsTest static void selfReferences() {
        Wide22D__c r = saved();
        Assert.isNull(failure('self', 'BEFORE_UPDATE', r));
        Assert.areEqual('P.BEFORE_UPDATE1 SELF_REFERENCE_FROM_TRIGGER SELF_REFERENCE_FROM_TRIGGER P.AFTER_UPDATE1', Wide22DLog.seen());
        Wide22DLog.arm('selfundelete', 'AFTER_DELETE');
        try { delete r; Assert.fail(); } catch (DmlException e) { Assert.isTrue(e.getMessage().contains('cannot recursively undelete itself')); }
        Wide22DLog.arm(null, null);
        delete r;
        Wide22DLog.arm('selfdelete', 'AFTER_UNDELETE');
        undelete r;
        Assert.areEqual('P.AFTER_UNDELETE1 SELF_REFERENCE_FROM_TRIGGER', Wide22DLog.seen());
    }

    @IsTest static void valuesAroundTriggers() {
        Wide22D__c bad = row();
        bad.Num__c = 123456;
        Wide22DLog.arm('log', null);
        try { insert bad; Assert.fail(); } catch (DmlException e) { Assert.areEqual('NUMBER_OUTSIDE_VALID_RANGE', e.getDmlStatusCode(0)); }
        Assert.areEqual('', Wide22DLog.seen());
        Database.insert(new List<Wide22D__c>{ bad, row() }, false);
        Assert.areEqual('P.BEFORE_INSERT1 P.AFTER_INSERT1', Wide22DLog.seen());

        Assert.areEqual('Wide22DTrigger: data changed by trigger for field Num: value outside of valid range on numeric field: (value has been hidden)', failure('range', 'BEFORE_INSERT', row()));
        Assert.isTrue(failure('target', 'BEFORE_INSERT', row()).contains('for field Lk: id value of incorrect type'));
        Assert.isTrue(failure('owner', 'BEFORE_INSERT', row()).contains('for field Owner ID: owner cannot be blank'));
        Wide22DLog.arm(null, null);
        Wide22DLog.other = saved().Id;
        Wide22D__c r = row();
        Assert.isNull(failure('id', 'BEFORE_INSERT', r));
        Assert.areNotEqual(Wide22DLog.other, r.Id);
    }

    @IsTest static void rollupTriggers() {
        Wide22D__c r = saved();
        Wide22DLog.arm('error', 'BEFORE_UPDATE');
        try { insert new Wide22DKid__c(Par__c = r.Id); Assert.fail(); } catch (DmlException e) {
            Assert.areEqual('Insert failed. First exception on row 0; first error: FIELD_CUSTOM_VALIDATION_EXCEPTION, nope: []', e.getMessage());
        }
        Wide22DLog.arm(null, null);
        insert new Wide22DKid__c(Par__c = r.Id);
        delete r;
        Wide22DLog.arm('count', 'AFTER_UNDELETE');
        undelete r;
        Assert.areEqual('P.AFTER_UNDELETE1 0 P.BEFORE_UPDATE1 P.AFTER_UPDATE1', Wide22DLog.seen());
    }

    @IsTest static void mergeTriggers() {
        Contact a = new Contact(LastName = 'Alpha'), b = new Contact(LastName = 'Beta'), c = new Contact(LastName = 'Gamma');
        insert new List<Contact>{ a, b, c };
        Wide22DLog.arm('error', 'BEFORE_DELETE');
        Database.MergeResult m = Database.merge(a, b, false);
        Assert.isFalse(m.isSuccess());
        Assert.areEqual('DELETE_FAILED', String.valueOf(m.getErrors()[0].getStatusCode()));
        Wide22DLog.arm('error', 'BEFORE_UPDATE');
        try { merge a b; Assert.fail(); } catch (DmlException e) {
            Assert.isTrue(e.getMessage().startsWith('Merge failed. First exception on row 0 with id ' + a.Id), e.getMessage());
        }
        Assert.areEqual(3, [SELECT COUNT() FROM Contact]);
        Integer before = Limits.getDmlStatements();
        Wide22DLog.arm('limit', 'AFTER_UPDATE');
        merge a new List<Contact>{ b, c };
        Assert.areEqual('C.BEFORE_DELETE2 C.AFTER_DELETE2 C.BEFORE_UPDATE1 C.AFTER_UPDATE1 ' + (before + 1), Wide22DLog.seen());
        Wide22DLog.arm('master', 'AFTER_UNDELETE');
        undelete b;
        Assert.areEqual('C.AFTER_UNDELETE1 false', Wide22DLog.seen());
    }

    @IsTest static void loadedRows() {
        Wide22D__c r = (Wide22D__c) Test.loadData(Wide22D__c.SObjectType, 'Wide22DGood')[0];
        Assert.areEqual('dflt', r.Txt__c);
        Assert.areEqual(4, r.Fml__c);
        try { Test.loadData(Wide22D__c.SObjectType, 'Wide22DBad'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Required fields are missing: [Req__c]', e.getMessage()); }
        try { Test.loadData(Wide22D__c.SObjectType, 'Wide22DFml'); Assert.fail(); } catch (StringException e) {
            Assert.areEqual('Error in CSV resource \'Wide22DFml\' line 2: Cannot set the value of a calculated field', e.getMessage());
        }
    }

    @IsTest static void fixedSearchOrder() {
        Contact a = new Contact(LastName = 'Alpha'), b = new Contact(LastName = 'Beta');
        insert new List<Contact>{ a, b };
        List<Id> ids = new List<Id>{ b.Id, null };
        Test.setFixedSearchResults(ids);
        ids.add(a.Id);
        Assert.areEqual(b.Id, [FIND 'x' RETURNING Contact(Id LIMIT 1)][0][0].Id);
        Assert.areEqual(a.Id, [FIND 'x' RETURNING Contact(Id LIMIT 1 OFFSET 1)][0][0].Id);
    }

    @IsTest static void runAsChecks() {
        User u = person();
        Assert.areEqual(1, Limits.getRunAs());
        System.runAs(new Version(1, 0)) { Assert.isTrue(Test.isRunningTest()); }
        try { System.runAs(new User()) { Assert.fail(); } } catch (DmlException e) { Assert.areEqual('REQUIRED_FIELD_MISSING', e.getDmlStatusCode(0)); }
        update new User(Id = u.Id, IsActive = false);
        try { System.runAs(u) { Assert.fail(); } } catch (TypeException e) { Assert.areEqual('System.runAs can only be used with an active user', e.getMessage()); }
    }

    @IsTest static void testApiEdges() {
        try { Test.testInstall(null, null); Assert.fail(); } catch (NullPointerException e) { Assert.areEqual('Null script passed into Test.testInstall()', e.getMessage()); }
        try { Test.testUninstall(null); Assert.fail(); } catch (NullPointerException e) { Assert.areEqual('Null script passed into Test.testUninstall()', e.getMessage()); }
        try { Test.testSandboxPostCopyScript(null, null, null, null); Assert.fail(); } catch (NullPointerException e) { Assert.areEqual('Null script passed into Test.testSandboxPostCopyScript()', e.getMessage()); }
        Contact c = new Contact(LastName = 'Alpha');
        Database.SaveResult r = Database.insert(c);
        Assert.areEqual('Database.SaveResult[getErrors=();getId=' + c.Id + ';isSuccess=true;]', String.valueOf(r));
        delete c;
        try { Test.setCreatedDate(c.Id, Datetime.now()); Assert.fail(); } catch (NoDataFoundException e) { Assert.isTrue(e.getMessage().contains('part of this transaction')); }
    }
}
