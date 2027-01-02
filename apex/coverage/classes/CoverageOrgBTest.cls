@IsTest
private class CoverageOrgBTest {
    private static String code(Database.SaveResult r) {
        return r.isSuccess() ? 'ok' : String.valueOf(r.getErrors()[0].getStatusCode());
    }

    private static User newUser(String alias) {
        return new User(Alias = alias, Email = 'orgb@example.com', EmailEncodingKey = 'UTF-8', LastName = 'Tester',
            LanguageLocaleKey = 'en_US', LocaleSidKey = 'en_US', TimeZoneSidKey = 'America/Los_Angeles',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Standard User'].Id, Username = 'orgb.user@example.com');
    }

    @IsTest
    static void lookupsAreValidated() {
        Account a = new Account(Name = 'Acme');
        insert a;
        Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', code(Database.insert(new Contact(LastName = 'L', AccountId = '001000000000099'), false)));
        Database.SaveResult wrong = Database.insert(new Contact(LastName = 'L', AccountId = UserInfo.getUserId()), false);
        Assert.areEqual('Account ID: id value of incorrect type: ' + UserInfo.getUserId(), wrong.getErrors()[0].getMessage());
        Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', code(Database.insert(new Case(ContactId = '003000000000099'), false)));
        Assert.areEqual('INVALID_CROSS_REFERENCE_KEY', code(Database.insert(new Task(WhatId = '001000000000099'), false)));
        Assert.areEqual('INVALID_CROSS_REFERENCE_KEY', code(Database.insert(new Account(Name = 'x', OwnerId = '005000000000099'), false)));
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', code(Database.insert(new Task(WhoId = a.Id), false)));
        Assert.areEqual('ok', code(Database.insert(new Task(WhatId = a.Id), false)));
        delete a;
        Assert.areEqual('ENTITY_IS_DELETED', code(Database.insert(new Contact(LastName = 'L', AccountId = a.Id), false)));
    }

    @IsTest
    static void lineItemsNeedOnePrice() {
        Opportunity o = new Opportunity(Name = 'O', StageName = 'Prospecting', CloseDate = Date.newInstance(2030, 1, 1));
        insert o;
        Product2 p = new Product2(Name = 'P');
        insert p;
        PricebookEntry pe = new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = p.Id, UnitPrice = 100, IsActive = true);
        insert pe;
        OpportunityLineItem l = new OpportunityLineItem(OpportunityId = o.Id, PricebookEntryId = pe.Id, Quantity = 2);
        Assert.areEqual('field integrity exception: TotalPrice (total price must be specified)', Database.insert(l, false).getErrors()[0].getMessage());
        l.UnitPrice = 80;
        l.TotalPrice = 160;
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', code(Database.insert(l, false)));
        l.TotalPrice = null;
        insert l;
        l = [SELECT UnitPrice, TotalPrice, Quantity FROM OpportunityLineItem WHERE Id = :l.Id];
        Assert.areEqual('80.00|160.00|2.00', l.UnitPrice + '|' + l.TotalPrice + '|' + l.Quantity);
        Assert.areEqual('100.00', String.valueOf([SELECT UnitPrice FROM PricebookEntry WHERE Id = :pe.Id].UnitPrice));
    }

    @IsTest
    static void eventsNeedTimes() {
        Datetime start = Datetime.newInstanceGmt(2030, 1, 1, 10, 0, 0);
        Assert.areEqual('Required fields are missing: [DurationInMinutes]', Database.insert(new Event(Subject = 's'), false).getErrors()[0].getMessage());
        Assert.areEqual('Required fields are missing: [ActivityDateTime]', Database.insert(new Event(Subject = 's', DurationInMinutes = 30), false).getErrors()[0].getMessage());
        Assert.areEqual('Required fields are missing: [ActivityDate]', Database.insert(new Event(Subject = 's', IsAllDayEvent = true), false).getErrors()[0].getMessage());
        Assert.areEqual('Event duration cannot be negative', Database.insert(new Event(StartDateTime = start, EndDateTime = start.addHours(-1)), false).getErrors()[0].getMessage());
        Assert.areEqual('ok', code(Database.insert(new Event(ActivityDateTime = start, DurationInMinutes = 30), false)));
    }

    @IsTest
    static void dmlErrorsCarryDetails() {
        Account a = new Account(Name = 'Acme');
        insert a;
        try {
            insert a;
            Assert.fail('insert with id');
        } catch (DmlException e) {
            Assert.areEqual('INVALID_FIELD_FOR_INSERT_UPDATE', e.getDmlStatusCode(0));
            Assert.areEqual('cannot specify Id in an insert call', e.getDmlMessage(0));
        }
        try {
            undelete a;
            Assert.fail('undelete live');
        } catch (DmlException e) {
            Assert.areEqual('UNDELETE_FAILED', e.getDmlStatusCode(0));
            Assert.areEqual('Entity is not in the recycle bin', e.getDmlMessage(0));
        }
        Assert.areEqual('INVALID_ID_FIELD', String.valueOf(Database.emptyRecycleBin(a).getErrors()[0].getStatusCode()));
        Assert.isNull(Database.update(new Account(Id = '001000000000099'), false).getId());
        Assert.isNotNull(Database.delete((Id) '001000000000099', false).getId());
        Assert.areEqual('INVALID_CROSS_REFERENCE_KEY', String.valueOf(Database.upsert(new Account(Id = '001000000000099', Name = 'x'), false).getErrors()[0].getStatusCode()));
        Assert.isTrue(Database.upsert(new Account(), false).isCreated());
        try {
            Database.upsert(new List<Account>{ a, a }, false);
            Assert.fail('duplicate upsert');
        } catch (ListException e) {
            Assert.areEqual('Before Insert or Upsert list must not have two identically equal elements', e.getMessage());
        }
        Assert.areEqual('INVALID_ID_FIELD', String.valueOf(Database.merge(a, a, false).getErrors()[0].getStatusCode()));
        Assert.areEqual('INVALID_CROSS_REFERENCE_KEY', String.valueOf(Database.merge(a, (Id) '001000000000099', false).getErrors()[0].getStatusCode()));
        List<Database.DeleteResult> deleted = Database.delete(new List<Id>{ a.Id, a.Id }, false);
        Assert.isTrue(deleted[0].isSuccess() && deleted[1].isSuccess());
    }

    @IsTest
    static void sobjectPutIsChecked() {
        Account a = new Account();
        Assert.isNull(a.getQuickActionName());
        try {
            a.put('Nope', 1);
            Assert.fail('unknown field');
        } catch (SObjectException e) {
            Assert.areEqual('Invalid field Nope for Account', e.getMessage());
        }
        try {
            a.put('NumberOfEmployees', 'x');
            Assert.fail('wrong type');
        } catch (SObjectException e) {
            Assert.areEqual('Illegal assignment from String to Integer', e.getMessage());
        }
    }

    @IsTest
    static void userRules() {
        Assert.areEqual('REQUIRED_FIELD_MISSING', code(Database.insert(newUser(null), false)));
        Assert.areEqual('STRING_TOO_LONG', code(Database.insert(newUser('toolongalias'), false)));
        User u = newUser('orgb');
        insert u;
        u = [SELECT ForecastEnabled, CommunityNickname, DigestFrequency FROM User WHERE Id = :u.Id];
        Assert.isFalse(u.ForecastEnabled);
        Assert.isNotNull(u.CommunityNickname);
        Assert.areEqual('D', u.DigestFrequency);
        Assert.areEqual(1, [SELECT COUNT() FROM PermissionSetAssignment WHERE AssigneeId = :u.Id]);
        try {
            Database.delete(u.Id, false);
            Assert.fail('user delete');
        } catch (TypeException e) {
            Assert.areEqual('DML operation DELETE not allowed on User', e.getMessage());
        }
    }

    @IsTest
    static void platformApis() {
        System.runAs(new User(Id = UserInfo.getUserId())) {
            insert new Group(Name = 'g');
        }
        Assert.areEqual(2, Limits.getDmlStatements());
        Integer c = [SELECT COUNT() FROM Contact];
        Assert.areEqual(1, Limits.getQueryRows());
        Assert.areEqual(10000000, Limits.getLimitHeapSize());
        Assert.areEqual(200, Limits.getLimitAsyncCalls());
        Integer caught = 0;
        try { UserInfo.isCurrentUserLicensed('ns'); } catch (TypeException e) { caught++; }
        try { Test.setCreatedDate('001000000000099', Datetime.now()); } catch (NoDataFoundException e) { caught++; }
        try { System.schedule('j', '0 0 0 1 1 ? 2099', null); } catch (NullPointerException e) { caught++; }
        try { System.abortJob('707000000000099'); } catch (StringException e) { caught++; }
        try { System.enqueueJob(null); } catch (NullPointerException e) { caught++; }
        try { AsyncInfo.getCurrentQueueableStackDepth(); } catch (AsyncException e) { caught++; }
        Assert.areEqual(6, caught);
    }

    @IsTest
    static void securityAndEmail() {
        insert new Account(Name = 'Acme');
        Account a = [SELECT Name, CreatedDate FROM Account];
        SObjectAccessDecision d = Security.stripInaccessible(AccessType.UPDATABLE, new List<Account>{ a });
        Assert.isTrue(d.getRemovedFields().get('Account').contains('CreatedDate'));
        Assert.isTrue(d.getModifiedIndexes().contains(0));
        Messaging.SingleEmailMessage m = new Messaging.SingleEmailMessage();
        List<Messaging.SendEmailResult> r = Messaging.sendEmail(new List<Messaging.SingleEmailMessage>{ m }, false);
        Assert.areEqual('Add a recipient (To, CC, or BCC) to send an email.', r[0].getErrors()[0].getMessage());
        m.setTargetObjectId('003000000000099');
        m.setPlainTextBody('b');
        r = Messaging.sendEmail(new List<Messaging.SingleEmailMessage>{ m }, false);
        Assert.areEqual('invalid cross reference id', r[0].getErrors()[0].getMessage());
    }
}
