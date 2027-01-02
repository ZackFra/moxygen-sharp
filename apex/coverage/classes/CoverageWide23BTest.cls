@IsTest
private class CoverageWide23BTest {
    static final String MISSING = 'SObject row was retrieved via SOQL without querying the requested field: ';

    static Account seed() {
        Account a = new Account(Name = 'Wide', NumberOfEmployees = 7, Industry = 'Energy', BillingCity = 'Paris');
        insert a;
        insert new List<Contact>{
            new Contact(LastName = 'One', AccountId = a.Id, Birthdate = Date.newInstance(2001, 12, 3)),
            new Contact(LastName = 'Two', AccountId = a.Id)
        };
        return a;
    }

    @IsTest static void parentsNeedSelection() {
        Account a = seed();
        Contact c = [SELECT AccountId FROM Contact WHERE LastName = 'One'];
        try { Object p = c.Account; Assert.fail(); } catch (SObjectException e) { Assert.areEqual(MISSING + 'Contact.Account', e.getMessage()); }
        try { c.getSObject('Account'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual(MISSING + 'Contact.Account', e.getMessage()); }

        List<Contact> cs = [SELECT Account.Name FROM Contact ORDER BY LastName];
        Assert.isTrue(cs[0].Account === cs[1].Account);
        try { cs[0].get('Account.Name'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Invalid field Account.Name for Contact', e.getMessage()); }
        Assert.areEqual(cs[0].Account.Name, cs[0].getSObject('Account').get('Name'));

        Account parent = [SELECT (SELECT LastName FROM Contacts) FROM Account WHERE Id = :a.Id];
        Contact child = parent.Contacts[0];
        Assert.isFalse(child.isSet('AccountId'));
        try { Id link = child.AccountId; Assert.fail(); } catch (SObjectException e) { Assert.areEqual(MISSING + 'Contact.AccountId', e.getMessage()); }
        child.AccountId = a.Id;
        Assert.areEqual(a.Id, child.AccountId);

        Task t = new Task(WhatId = a.Id, Subject = 's');
        insert t;
        Task x = [SELECT What.Name FROM Task WHERE Id = :t.Id];
        try { x.What.get('Type'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual(MISSING + 'Name.Type', e.getMessage()); }
    }

    @IsTest static void addresses() {
        Account a = seed();
        Assert.isNull(a.BillingAddress);
        Account x = [SELECT BillingAddress FROM Account WHERE Id = :a.Id];
        Assert.areEqual('Paris', ((Address) x.get('BillingAddress')).getCity());
        try { String city = x.BillingCity; Assert.fail(); } catch (SObjectException e) { Assert.areEqual(MISSING + 'Account.BillingCity', e.getMessage()); }
        Account y = [SELECT BillingCity FROM Account WHERE Id = :a.Id];
        try { y.get('BillingAddress'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual(MISSING + 'Account.BillingAddress', e.getMessage()); }
    }

    @IsTest static void aggregates() {
        seed();
        List<Integer> none = new List<Integer>();
        try { Database.query('SELECT Id FROM Account WHERE Name IN :none'); Assert.fail(); }
        catch (QueryException e) { Assert.areEqual('Invalid bind expression type of Integer for column of type String', e.getMessage()); }

        AggregateResult r = [SELECT MAX(NumberOfEmployees) m FROM Account];
        Assert.isTrue(r.get('m') instanceof Integer);
        Assert.isNull(r.get('Id'));
        Assert.areEqual('AggregateResult', String.valueOf(r.getSObjectType()));
        try { r.isSet('m'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Invalid field: m', e.getMessage()); }
        Assert.areEqual(1, [SELECT Industry FROM Account GROUP BY Industry].size());

        try { Database.query('SELECT COUNT(IsDeleted) FROM Account'); Assert.fail(); }
        catch (QueryException e) { Assert.areEqual('field IsDeleted does not support aggregate operator COUNT', e.getMessage()); }
        try { Database.query('SELECT COUNT(Industry) FROM Account GROUP BY Industry'); Assert.fail(); }
        catch (QueryException e) { Assert.areEqual('Grouped field should not be aggregated: Industry', e.getMessage()); }

        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE WEEK_IN_MONTH(Birthdate) = 1]);
        AggregateResult w = [SELECT WEEK_IN_MONTH(Birthdate) w FROM Contact WHERE Birthdate != null GROUP BY WEEK_IN_MONTH(Birthdate)];
        Assert.areEqual(1, w.get('w'));
    }

    @IsTest static void search() {
        Account a = seed();
        Test.setFixedSearchResults(new List<Id>{ a.Id, [SELECT Id FROM Contact LIMIT 1].Id });
        List<List<SObject>> found = [FIND 'Wide' RETURNING Account(Name), Contact(Account.Name)];
        try { found[0][0].get('Phone'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual(MISSING + 'Account.Phone', e.getMessage()); }
        Assert.areEqual(a.Id, found[1][0].get('AccountId'));
        try { Search.query('FIND \'Wide\' RETURNING Account(Name WHERE Nope = 1)'); Assert.fail(); }
        catch (QueryException e) { Assert.isTrue(e.getMessage().startsWith('No such column \'Nope\'')); }
        try { Search.query('FIND \'Wide\' RETURNING Account(Name, (SELECT Id FROM Contacts))'); Assert.fail(); }
        catch (QueryException e) { Assert.areEqual('unexpected token: \'(\'', e.getMessage()); }
        SObject last = Search.query('FIND \'Wide\' RETURNING Account(Name), Account(Industry)')[0][0];
        Assert.areEqual('Energy', last.get('Industry'));
        Assert.isFalse(last.getPopulatedFieldsAsMap().containsKey('Name'));
    }

    @IsTest static void dmlEdges() {
        Case k = new Case(Subject = 's');
        insert k;
        k = [SELECT CaseNumber FROM Case WHERE Id = :k.Id];
        Database.UpsertResult u = Database.upsert(k, Case.CaseNumber, false);
        Assert.areEqual('CaseNumber not specified', u.getErrors()[0].getMessage());

        Database.DMLOptions d = new Database.DMLOptions();
        d.allowFieldTruncation = true;
        Contact c = new Contact(LastName = 'Z', Email = 'x'.repeat(70) + '@example.com');
        Assert.isTrue(Database.insert(c, d).isSuccess());
        Assert.areEqual(80, [SELECT Email FROM Contact WHERE Id = :c.Id].Email.length());

        Assert.isNull(Account.SObjectType.newSObject('012000000000000AAA', false).get('RecordTypeId'));
        try { Account.SObjectType.newSObject('012000000000000AAA', true); Assert.fail(); }
        catch (SObjectException e) { Assert.areEqual('Record Type is Unavailable', e.getMessage()); }
    }
}
