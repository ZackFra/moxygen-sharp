@IsTest
private class CoverageWide21BTest {
    static Account seed() {
        Account a = new Account(Name = 'Zq', Phone = '1');
        insert a;
        insert new Contact(LastName = 'Zc', AccountId = a.Id, Birthdate = Date.newInstance(2000, 1, 1));
        return a;
    }

    static String missing(SObject row, String field) {
        try { row.get(field); } catch (SObjectException e) { return e.getMessage().substringAfter('field: '); }
        return 'ok';
    }

    static String bind(String soql, Object v) {
        try { Database.queryWithBinds(soql, new Map<String, Object>{ 'v' => v }, AccessLevel.SYSTEM_MODE); } catch (QueryException e) { return e.getMessage(); }
        return 'ok';
    }

    static String refusal(SObject row) {
        Database.SaveResult r = Database.insert(row, false);
        return r.isSuccess() ? 'ok' : r.getErrors()[0].getMessage();
    }

    static String blocked(Id target) {
        Database.DeleteResult r = Database.delete(target, false);
        return r.isSuccess() ? 'ok' : r.getErrors()[0].getMessage();
    }

    static String restored(Id target) {
        Database.UndeleteResult r = Database.undelete(target, false);
        return r.isSuccess() ? 'ok' : r.getErrors()[0].getMessage();
    }

    @IsTest static void relatedRowsTrackSelectedFields() {
        Account a = seed();
        Contact c = [SELECT Account.Name FROM Contact WHERE AccountId = :a.Id];
        Assert.areEqual('Account.Phone', missing(c.Account, 'Phone'));
        Assert.areEqual('ok', missing(c.Account, 'Name'));
        Assert.isTrue(c.Account.isSet('Name'));
        Account p = [SELECT (SELECT LastName FROM Contacts) FROM Account WHERE Id = :a.Id];
        Assert.areEqual('Contact.Email', missing(p.Contacts[0], 'Email'));
        Contact bare = [SELECT Id FROM Contact WHERE AccountId = :a.Id];
        try { SObject up = bare.Account; Assert.fail('expected an error'); } catch (SObjectException e) { Assert.isTrue(e.getMessage().endsWith('Contact.Account')); }
    }

    @IsTest static void bindTypes() {
        Assert.areEqual('Invalid bind expression type of Integer for column of type String', bind('SELECT Id FROM Account WHERE Name = :v', 5));
        Assert.areEqual('Invalid bind expression type of String for column of type Integer', bind('SELECT Id FROM Account WHERE NumberOfEmployees = :v', 'x'));
        Assert.areEqual('Invalid bind expression type of Datetime for column of type Date', bind('SELECT Id FROM Contact WHERE Birthdate = :v', Datetime.now()));
        Assert.areEqual('Invalid bind expression type of Integer for column of type String', bind('SELECT Id FROM Contact WHERE Account.Name IN :v', new List<Integer>{ 1 }));
        Assert.areEqual('ok', bind('SELECT Id FROM Account WHERE AnnualRevenue = :v', 5));
        Assert.areEqual('ok', bind('SELECT Id FROM Account WHERE CreatedDate > :v', Date.today()));
    }

    @IsTest static void inLists() {
        seed();
        insert new Contact(LastName = 'Zd');
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE Birthdate IN (null)]);
        Assert.areEqual(2, [SELECT COUNT() FROM Contact WHERE Birthdate IN (null, 2000-01-01)]);
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE Birthdate IN (2000-01-01, 2001-01-01)]);
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE AccountId NOT IN (null)]);
    }

    @IsTest static void addressAndAccess() {
        Account a = new Account(Name = 'Zq', BillingCity = 'c');
        insert a;
        Account x = [SELECT BillingAddress FROM Account WHERE Id = :a.Id];
        Assert.isTrue(String.valueOf(x).contains('BillingAddress=API address [ null, c, null, null, null, null, null, null, null, null]'));
        Account y = [SELECT UserRecordAccess.HasReadAccess FROM Account WHERE Id = :a.Id];
        Assert.isTrue(y.UserRecordAccess.HasReadAccess);
    }

    @IsTest static void standardDefaults() {
        Account a = seed();
        SObject row = [SELECT LastViewedDate, LastReferencedDate FROM Account WHERE Id = :a.Id];
        Assert.isNotNull(row.get('LastViewedDate'));
        Assert.isNotNull(row.get('LastReferencedDate'));
        Campaign m = new Campaign(Name = 'm');
        insert m;
        Assert.isNull([SELECT HierarchyActualCost FROM Campaign WHERE Id = :m.Id].HierarchyActualCost);
        update new Campaign(Id = m.Id, Name = 'n');
        Assert.areEqual(0, [SELECT HierarchyActualCost FROM Campaign WHERE Id = :m.Id].HierarchyActualCost);
        Assert.areEqual('missing required field: [ParentId]', refusal(new CaseComment(CommentBody = 'x')));
        Assert.areEqual('Required fields are missing: [Body]', refusal(new FeedItem(ParentId = a.Id)));
        Assert.areEqual('Status: bad value for restricted picklist field: Nope', refusal(new Contract(AccountId = a.Id, Status = 'Nope')));
    }

    @IsTest static void deletes() {
        Account a = seed();
        Contact c = [SELECT Id FROM Contact WHERE AccountId = :a.Id];
        Order o = new Order(AccountId = a.Id, EffectiveDate = Date.today(), Status = 'Draft');
        insert o;
        Asset s = new Asset(Name = 's', AccountId = a.Id, ContactId = c.Id);
        insert s;
        Campaign m = new Campaign(Name = 'm', IsActive = true);
        insert m;
        insert new CampaignMember(CampaignId = m.Id, ContactId = c.Id);
        delete c;
        Assert.areEqual(0, [SELECT NumberOfContacts FROM Campaign WHERE Id = :m.Id].NumberOfContacts);
        Assert.isNull([SELECT ContactId FROM Asset WHERE Id = :s.Id].ContactId);
        undelete c;
        Assert.areEqual(1, [SELECT NumberOfContacts FROM Campaign WHERE Id = :m.Id].NumberOfContacts);
        Assert.areEqual(c.Id, [SELECT ContactId FROM Asset WHERE Id = :s.Id].ContactId);
        delete c;
        delete a;
        Assert.areEqual(0, [SELECT COUNT() FROM Order WHERE Id = :o.Id]);
        Assert.areEqual('Entity is not in the recycle bin', restored(c.Id));
        undelete a;
        Assert.areEqual(1, [SELECT COUNT() FROM Order WHERE Id = :o.Id]);
    }

    @IsTest static void restrictions() {
        Account a = seed();
        Contact c = [SELECT Id FROM Contact WHERE AccountId = :a.Id];
        Case k = new Case(ContactId = c.Id);
        insert k;
        Assert.isTrue(blocked(c.Id).contains('associated with the following cases.'));
        CaseComment note = new CaseComment(ParentId = k.Id, CommentBody = 'x');
        insert note;
        delete k;
        undelete k;
        Assert.areEqual(1, [SELECT COUNT() FROM CaseComment WHERE ParentId = :k.Id]);
        Group g = new Group(Name = 'g21');
        insert g;
        delete g;
        Assert.areEqual('Entity type is not undeletable', restored(g.Id));
    }

    @IsTest static void lastActivity() {
        Account a = seed();
        Task t = new Task(WhatId = a.Id, Status = 'Completed', ActivityDate = Date.today());
        insert t;
        delete t;
        Assert.isNull([SELECT LastActivityDate FROM Account WHERE Id = :a.Id].LastActivityDate);
        undelete t;
        Assert.areEqual(Date.today(), [SELECT LastActivityDate FROM Account WHERE Id = :a.Id].LastActivityDate);
    }
}
