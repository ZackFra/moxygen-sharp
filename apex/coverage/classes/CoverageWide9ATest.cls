@IsTest
private class CoverageWide9ATest {
    static User makeUser() {
        User u = new User(LastName = 'W9', Alias = 'w9a', Email = 'w9a@example.com', Username = 'w9a@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Standard User'].Id);
        insert u;
        return u;
    }

    @IsTest
    static void apostropheInsideDoubleQuotedLiteral() {
        insert new Wide9A__c(Name = 'Club');
        Database.SaveResult r = Database.insert(new Wide9A__c(Name = 'President\'s Club'), false);
        Assert.areEqual('No club', r.getErrors()[0].getMessage());
    }

    @IsTest
    static void numberOutsideRange() {
        insert new Wide9A__c(Name = 'a', N__c = 999.99);
        Database.SaveResult r = Database.insert(new Wide9A__c(Name = 'b', N__c = 1000), false);
        Assert.areEqual(StatusCode.NUMBER_OUTSIDE_VALID_RANGE, r.getErrors()[0].getStatusCode());
        Assert.areEqual('N: value outside of valid range on numeric field: 1000', r.getErrors()[0].getMessage());
    }

    @IsTest
    static void nullObjectDatetime() {
        Object none = null;
        Assert.isNull(Datetime.valueOf(none));
        Assert.areEqual(2020, Datetime.valueOf('2020-05-05 10:00:00').year());
    }

    @IsTest
    static void triggerContextOutsideDelivery() {
        EventBus.TriggerContext c = EventBus.TriggerContext.currentContext();
        Assert.isNull(c.getResumeCheckpoint());
        Boolean refused = false;
        try { c.setResumeCheckpoint('1'); } catch (EventBus.InvalidReplayIdException e) { refused = true; }
        Assert.isTrue(refused);
    }

    @IsTest
    static void eventFlowHasContextAndFailsQuietly() {
        EventBus.publish(new Wide9A__e(Message__c = 'fail'));
        Test.getEventBus().deliver();
        Assert.areEqual(0, [SELECT COUNT() FROM FlowLog__c WHERE Name LIKE 'w9%']);
        EventBus.publish(new Wide9A__e(Message__c = 'ok'));
        Test.getEventBus().deliver();
        Assert.isNotNull(CovW9Action.checkpoint);
        Assert.areEqual(1, [SELECT COUNT() FROM FlowLog__c WHERE Name LIKE 'w9%']);
    }

    @IsTest
    static void mixedUpsertIsAtomic() {
        Contact c = new Contact(LastName = 'c');
        insert c;
        c.FirstName = 'f';
        try {
            Database.upsert(new List<SObject>{ new Account(Name = 'a'), new Account(Id = '001000000000099'), c }, true);
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE Name = 'a']);
        }
    }

    @IsTest
    static void quoteTotalsAndSync() {
        Id book = Test.getStandardPricebookId();
        Account a = new Account(Name = 'a');
        insert a;
        Product2 p = new Product2(Name = 'p', IsActive = true);
        insert p;
        PricebookEntry pe = new PricebookEntry(Pricebook2Id = book, Product2Id = p.Id, UnitPrice = 100, IsActive = true);
        insert pe;
        Opportunity o = new Opportunity(Name = 'o', StageName = 'Prospecting', CloseDate = Date.today(), Pricebook2Id = book, AccountId = a.Id);
        insert o;
        Quote q = new Quote(Name = 'q', OpportunityId = o.Id, Pricebook2Id = book, Tax = 5);
        insert q;
        QuoteLineItem l = new QuoteLineItem(QuoteId = q.Id, PricebookEntryId = pe.Id, Quantity = 2, UnitPrice = 100, Discount = 10);
        insert l;
        update new QuoteLineItem(Id = l.Id, Discount = 20);
        q = [SELECT AccountId, Subtotal, TotalPrice, GrandTotal, Discount, LineItemCount FROM Quote WHERE Id = :q.Id];
        Assert.areEqual(a.Id, q.AccountId);
        Assert.areEqual(200, q.Subtotal);
        Assert.areEqual(160, q.TotalPrice);
        Assert.areEqual(165, q.GrandTotal);
        Assert.areEqual(20, q.Discount);
        Assert.areEqual(1, q.LineItemCount);
        update new Opportunity(Id = o.Id, SyncedQuoteId = q.Id);
        Assert.areEqual(160, [SELECT Amount FROM Opportunity WHERE Id = :o.Id].Amount);
        Assert.areEqual(1, [SELECT COUNT() FROM OpportunityLineItem WHERE OpportunityId = :o.Id]);
        delete l;
        Assert.areEqual(0, [SELECT COUNT() FROM OpportunityLineItem WHERE OpportunityId = :o.Id]);
    }

    @IsTest
    static void customSettingsNeedAccess() {
        User u = makeUser();
        System.runAs(u) {
            Assert.isFalse(Schema.SObjectType.Wide8Cfg__c.isAccessible());
            Assert.isFalse(Schema.SObjectType.Wide8Cfg__c.isCreateable());
            Boolean refused = false;
            try { Integer n = [SELECT COUNT() FROM Wide8Cfg__c WITH USER_MODE]; } catch (SecurityException e) { refused = true; }
            Assert.isTrue(refused);
            Assert.isNotNull(Wide8Cfg__c.getOrgDefaults());
        }
        insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = [SELECT Id FROM PermissionSet WHERE Name = 'Wide9A_Access'].Id);
        System.runAs(u) {
            Assert.isTrue(Schema.SObjectType.Wide8Cfg__c.isAccessible());
            Assert.isFalse(Schema.SObjectType.Wide8Cfg__c.isUpdateable());
        }
    }

    @IsTest
    static void expiredAssignmentIsGone() {
        User u = makeUser();
        Id ps = [SELECT Id FROM PermissionSet WHERE Name = 'Wide9A_Access'].Id;
        insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = ps, ExpirationDate = System.now().addDays(-1));
        System.runAs(u) { Assert.isFalse(Schema.SObjectType.Wide8Cfg__c.isAccessible()); }
        Assert.areEqual(0, [SELECT COUNT() FROM PermissionSetAssignment WHERE AssigneeId = :u.Id AND PermissionSetId = :ps]);
    }

    @IsTest
    static void queuedJobKeepsItsUser() {
        User u = makeUser();
        Test.startTest();
        Id job;
        System.runAs(u) { job = System.enqueueJob(new CovW9Action()); }
        Test.stopTest();
        Assert.areEqual('W9', CovW9Action.who);
        Assert.areNotEqual('707000000000001', String.valueOf(job).left(15));
    }
}
