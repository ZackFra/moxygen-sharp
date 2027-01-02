@IsTest
private class CoverageWide12BTest {
    static Account acct(String n) {
        Account a = new Account(Name = n, NumberOfEmployees = 10);
        insert a;
        return a;
    }

    static Opportunity opp(String n) {
        return new Opportunity(Name = 'w12' + n, StageName = 'Prospecting', CloseDate = Date.today());
    }

    static String failure(String soql) {
        try { Database.query(soql); } catch (Exception e) { return e.getMessage(); }
        return null;
    }

    static String dml(String mode, Opportunity o) {
        Wide12BLog.mode = mode;
        try {
            if (mode == 'delself') delete o;
            else if (o.Id == null) insert o;
            else update o;
        } catch (DmlException e) { return e.getMessage(); }
        return 'none';
    }

    @IsTest
    static void typeofElse() {
        Account a = acct('Acme');
        Task t = new Task(WhatId = a.Id, Subject = 'w12');
        insert t;
        Task r = [SELECT TYPEOF What WHEN Opportunity THEN Amount ELSE Name, Type END FROM Task WHERE Id = :t.Id];
        Assert.isTrue(r.What instanceof Name);
        Assert.areEqual('Account', r.What.Type);
        Assert.isTrue(JSON.serialize(r.What).contains('"type":"Name","url":"/services/data/v68.0/sobjects/Account/'));
        String msg;
        try { r.What.get('Site'); } catch (SObjectException e) { msg = e.getMessage(); }
        Assert.areEqual('Invalid field Site for Name', msg);
        try { r.What.get('Email'); } catch (SObjectException e) { msg = e.getMessage(); }
        Assert.isTrue(msg.endsWith('Name.Email'), msg);
        r = [SELECT TYPEOF What WHEN Opportunity THEN Amount END FROM Task WHERE Id = :t.Id];
        Assert.isNull(r.What);
        Assert.areEqual(a.Id, r.WhatId);
        r = [SELECT TYPEOF What WHEN Account THEN Owner.Name, Name END FROM Task WHERE Id = :t.Id];
        Assert.isTrue(r.What.getPopulatedFieldsAsMap().containsKey('Owner'));
    }

    @IsTest
    static void polymorphicFilters() {
        Account a = acct('Acme');
        Contact c = new Contact(LastName = 'Doe', FirstName = 'Jo');
        insert c;
        insert new Task(WhatId = a.Id, WhoId = c.Id, Subject = 'w12');
        Assert.areEqual(1, [SELECT COUNT() FROM Task WHERE Subject = 'w12' AND What.Name LIKE 'Acme%']);
        Assert.areEqual(1, [SELECT COUNT() FROM Task WHERE Who.Name = 'Jo Doe']);
        Set<String> names = new Set<String>{ 'Jo Doe' };
        Assert.areEqual(1, [SELECT COUNT() FROM Task WHERE Who.Name IN :names]);
        insert new Note(ParentId = a.Id, Title = 'n');
        Assert.areEqual(1, [SELECT COUNT() FROM Note WHERE Parent.Type = 'Account']);
    }

    @IsTest
    static void aggregateCasts() {
        acct('A');
        AggregateResult r = [SELECT SUM(NumberOfEmployees) s, MAX(NumberOfEmployees) m FROM Account];
        Assert.areEqual(10, (Integer) r.get('m'));
        Assert.areEqual(10, Integer.valueOf(r.get('s')));
        String msg;
        try { Integer i = (Integer) r.get('s'); } catch (TypeException e) { msg = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type Decimal to Integer', msg);
        try { Long l = (Long) r.get('s'); } catch (TypeException e) { msg = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type Decimal to Long', msg);
        AggregateResult d = (AggregateResult) Database.query('SELECT AVG(NumberOfEmployees) s FROM Account')[0];
        try { Integer i = (Integer) d.get('s'); } catch (TypeException e) { msg = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type Decimal to Integer', msg);
    }

    @IsTest
    static void nullLabels() {
        acct('A');
        AggregateResult r = [SELECT toLabel(Industry) k, COUNT(Id) n FROM Account GROUP BY Industry];
        Assert.isNull(r.get('k'));
        Assert.isFalse(r.getPopulatedFieldsAsMap().containsKey('k'));
        Assert.isFalse(JSON.serialize(r).contains('"k"'));
        SObject d = Database.query('SELECT toLabel(Industry) k, COUNT(Id) n FROM Account GROUP BY Industry')[0];
        Assert.isNull(d.get('k'));
        Assert.isFalse(d.getPopulatedFieldsAsMap().containsKey('k'));
        Account a = [SELECT toLabel(Industry) k FROM Account];
        Assert.isNull(a.get('k'));
        Assert.isFalse(a.getPopulatedFieldsAsMap().containsKey('k'));
    }

    @IsTest
    static void dateFilters() {
        Account a = acct('A');
        Date today = Date.today();
        Date born = Date.newInstance(2000, today.month(), today.day());
        Date other = born.addDays(100);
        insert new List<Contact>{
            new Contact(LastName = 'now', Birthdate = born, AccountId = a.Id),
            new Contact(LastName = 'later', Birthdate = other, AccountId = a.Id),
            new Contact(LastName = 'none', AccountId = a.Id)
        };
        Assert.areEqual('now', [SELECT LastName FROM Contact WHERE Birthdate = TODAY].LastName);
        Assert.areEqual(2, [SELECT COUNT() FROM Contact WHERE Birthdate != TODAY]);
        Assert.areEqual(3, [SELECT COUNT() FROM Contact WHERE Birthdate = THIS_YEAR]);
        Assert.areEqual(1, [SELECT (SELECT Id FROM Contacts WHERE Birthdate = THIS_MONTH) FROM Account].Contacts.size());
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Id IN (SELECT AccountId FROM Contact WHERE Birthdate = TODAY)]);
        Contact c = new Contact(LastName = 'w', Birthdate = Date.newInstance(2000, 3, 31));
        insert c;
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE Id = :c.Id AND WEEK_IN_YEAR(Birthdate) = 13]);
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE Id = :c.Id AND WEEK_IN_YEAR(Birthdate) IN (13, 26)]);
    }

    @IsTest
    static void searchLimits() {
        List<SObject> rows = new List<SObject>();
        for (Integer i = 0; i < 4; i++) rows.add(new Account(Name = 'Z' + i));
        for (Integer i = 0; i < 4; i++) rows.add(new Contact(LastName = 'Z' + i));
        insert rows;
        List<Id> ids = new List<Id>();
        for (SObject r : rows) ids.add(r.Id);
        Test.setFixedSearchResults(ids);
        List<List<SObject>> found = Search.query('FIND {Zed} RETURNING Account, Contact LIMIT 5');
        Assert.areEqual(3, found[0].size());
        Assert.areEqual(2, found[1].size());
        found = Search.query('FIND {Zed} RETURNING Account(Id LIMIT 1), Contact(Id) LIMIT 4');
        Assert.areEqual(3, found[1].size());
        String msg;
        try { Search.query('FIND {Zed} RETURNING Account(Id WITH x)'); } catch (QueryException e) { msg = e.getMessage(); }
        Assert.areEqual('unexpected token: \'WITH\'', msg);
        try { Search.query('FIND {Zed} RETURNING Account(Id OFFSET 1), Contact'); } catch (SearchException e) { msg = e.getMessage(); }
        Assert.areEqual('SOSL only supports OFFSET clause for single entity search', msg);
    }

    @IsTest
    static void mergeKeepsFiles() {
        Account a = acct('M');
        Account b = acct('B');
        ContentVersion v = new ContentVersion(Title = 'V', PathOnClient = 'v.txt', VersionData = Blob.valueOf('a'), FirstPublishLocationId = b.Id);
        insert v;
        Database.MergeResult r = Database.merge(a, b);
        Assert.isTrue(r.getUpdatedRelatedIds().size() >= 1);
        Assert.areEqual(0, [SELECT COUNT() FROM ContentDocumentLink WHERE LinkedEntityId = :a.Id]);
        undelete b;
        Assert.areEqual(1, [SELECT COUNT() FROM ContentDocumentLink WHERE LinkedEntityId = :b.Id]);
    }

    @IsTest
    static void relationQueries() {
        Account a = acct('A');
        Contact c = new Contact(LastName = 'x', AccountId = a.Id);
        insert c;
        delete c;
        Assert.areEqual(1, [SELECT (SELECT Id FROM Contacts) FROM Account WHERE Id = :a.Id ALL ROWS].Contacts.size());
        Assert.areEqual(1, [SELECT (SELECT Id FROM Contacts) FROM Account WHERE Site != 'q' ALL ROWS].Contacts.size());
        Assert.isTrue(failure('SELECT (SELECT Id FROM Nope) FROM Account').startsWith('Didn\'t understand relationship \'Nope\' in FROM part'));
        Assert.isTrue(failure('SELECT Account.Nope FROM Contact').startsWith('No such column \'Nope\' on entity \'Account\''));
        Assert.areEqual('only root queries support aggregate expressions', failure('SELECT (SELECT COUNT(Id) FROM Contacts) FROM Account'));
        Assert.areEqual('Cannot follow the same aggregate relationship twice: Contacts', failure('SELECT (SELECT Id FROM Contacts), (SELECT Id FROM Contacts) FROM Account'));
        Assert.areEqual('missing value at \'LIMIT\'', failure('SELECT Id FROM Account WHERE Id IN (SELECT AccountId FROM Contact LIMIT 1)'));
        Assert.areEqual('semi join sub selects can only query id fields, cannot use: \'LastName\'', failure('SELECT Id FROM Account WHERE Id IN (SELECT LastName FROM Contact)'));
        Assert.areEqual('Nesting of semi join sub-selects is not supported', failure('SELECT Id FROM Account WHERE Id IN (SELECT AccountId FROM Contact WHERE Id IN (SELECT ContactId FROM Case))'));
    }

    @IsTest
    static void triggerFailures() {
        List<Opportunity> rows = new List<Opportunity>{ opp('good'), opp('bad') };
        Wide12BLog.mode = 'err:AFTER_INSERT';
        try { insert rows; } catch (DmlException e) { Assert.areEqual('two', e.getDmlMessage(0)); }
        Assert.isNull(rows[0].Id);
        Wide12BLog.ops.clear();
        Wide12BLog.mode = 'err:BEFORE_INSERT';
        List<Database.SaveResult> saved = Database.insert(rows, false);
        Assert.areEqual(1, saved[1].getErrors().size());
        Assert.areEqual('BEFORE_INSERT:2 AFTER_INSERT:1 BEFORE_INSERT:1 AFTER_INSERT:1', String.join(Wide12BLog.ops, ' '));
        Wide12BLog.ops.clear();
        Wide12BLog.mode = 'log';
        upsert new List<Opportunity>{ rows[0], opp('new') };
        Assert.areEqual('BEFORE_INSERT:1 AFTER_INSERT:1 BEFORE_UPDATE:1 AFTER_UPDATE:1', String.join(Wide12BLog.ops, ' '));
        Wide12BLog.ops.clear();
        Wide12BLog.mode = 'clone';
        insert rows[0].clone();
        Assert.areEqual('clone', Wide12BLog.ops[1]);
    }

    @IsTest
    static void triggerGuards() {
        Opportunity o = opp('a');
        insert o;
        String msg = dml('updself', o);
        Assert.isTrue(msg.contains('SELF_REFERENCE_FROM_TRIGGER') && msg.contains('cannot recursively update itself'), msg);
        msg = dml('delself', o);
        Assert.isTrue(msg.contains('cannot recursively delete itself'), msg);
        msg = dml('olderr', o);
        Assert.isTrue(msg.contains('SObject row does not allow errors'), msg);
        msg = dml('add', opp('b'));
        Assert.isTrue(msg.contains('Collection is read-only'), msg);
        msg = dml('updnew', opp('c'));
        Assert.isTrue(msg.contains('DML statement cannot operate on trigger.new or trigger.old'), msg);
    }
}
