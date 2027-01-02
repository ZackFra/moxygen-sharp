@IsTest
private class CoverageWide7BTest {
    class DuplicateRule { }

    static Filter7Target__c target(String name, String kind, Integer size) {
        Filter7Target__c t = new Filter7Target__c(Name = name, Kind__c = kind, Size__c = size);
        insert t;
        return t;
    }

    static Boolean saves(String field, Id value) {
        Filter7Source__c s = new Filter7Source__c(Name = 's');
        s.put(field, value);
        return Database.insert(s, false).isSuccess();
    }

    @IsTest
    static void requiredLookupFilters() {
        Id id = target('n', 'k', 1).Id;
        Database.SaveResult r = Database.insert(new Filter7Source__c(Name = 's', Basic__c = id), false);
        Assert.areEqual(StatusCode.FIELD_FILTER_VALIDATION_EXCEPTION, r.getErrors()[0].getStatusCode());
        Assert.areEqual('Value does not exist or does not match filter criteria.', r.getErrors()[0].getMessage());
        Assert.areEqual('Basic__c', r.getErrors()[0].getFields()[0]);
        Assert.isTrue(saves('Basic__c', null));
        Assert.isTrue(saves('Opt__c', id));
        Assert.isTrue(saves('Off__c', id));
    }

    @IsTest
    static void dependentLookupFilters() {
        Account a = new Account(Name = 'a');
        Account b = new Account(Name = 'b');
        insert new List<Account>{ a, b };
        Filter7Target__c t = new Filter7Target__c(Name = 'n', Acct__c = a.Id);
        insert t;
        Assert.isTrue(saves('Dep__c', target('n', null, 1).Id));
        Filter7Source__c s = new Filter7Source__c(Name = 's', Acct__c = a.Id, Dep__c = t.Id);
        insert s;
        Database.SaveResult r = Database.update(new Filter7Source__c(Id = s.Id, Acct__c = b.Id), false);
        Assert.areEqual('Kinds differ', r.getErrors()[0].getMessage());
        t.Acct__c = b.Id;
        update t;
        Assert.isFalse(Database.update(new Filter7Source__c(Id = s.Id, Note__c = 'n'), false).isSuccess());
    }

    @IsTest
    static void lookupFilterCriteria() {
        Assert.isTrue(saves('Combo__c', target('n', 'b', 1).Id));
        Assert.isFalse(saves('Combo__c', target('n', 'A', 1).Id));
        Assert.isTrue(saves('Combo__c', target('n', null, 9).Id));
        Assert.isTrue(saves('Combo__c', target('Zq', 'X', 1).Id));
        Assert.isFalse(saves('Combo__c', target('zq', 'c', null).Id));
        Assert.isFalse(saves('Combo__c', target('n', 'x', 9).Id));
        Map<String, Schema.RecordTypeInfo> types = Filter7Target__c.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName();
        Filter7Target__c gold = new Filter7Target__c(Name = 'n', RecordTypeId = types.get('Gold').getRecordTypeId());
        Filter7Target__c silver = new Filter7Target__c(Name = 'n', RecordTypeId = types.get('Silver').getRecordTypeId());
        Account bad = new Account(Name = 'Bad');
        insert bad;
        Filter7Target__c deep = new Filter7Target__c(Name = 'n', Kind__c = 'k', Acct__c = bad.Id);
        insert new List<Filter7Target__c>{ gold, silver, deep };
        Assert.isTrue(saves('Tier__c', gold.Id));
        Assert.isFalse(saves('Tier__c', silver.Id));
        Assert.isFalse(saves('Deep__c', deep.Id));
        Assert.isTrue(saves('Deep__c', target('n', 'k', 1).Id));
        Assert.isFalse(saves('Deep__c', target('n', null, 1).Id));
    }

    @IsTest
    static void standardDuplicateRules() {
        List<SObject> rules = Database.query('SELECT Id, DeveloperName, IsActive FROM DuplicateRule WHERE SobjectType = \'Account\'');
        Assert.areEqual(1, rules.size());
        Assert.areEqual('Standard_Account_Duplicate_Rule', rules[0].get('DeveloperName'));
        Assert.areEqual(true, rules[0].get('IsActive'));
        Assert.areEqual(1, Database.countQuery('SELECT COUNT() FROM DuplicateRule WHERE DeveloperName = \'Block_Code\''));
        Assert.areEqual(1, Database.countQuery('SELECT COUNT() FROM MatchingRule WHERE SobjectType = \'Lead\''));

        insert new Contact(FirstName = 'Zyxw', LastName = 'Quarkson', Email = 'zq@example.com');
        Contact twin = new Contact(FirstName = 'Zyxw', LastName = 'Quarkson', Email = 'zq@example.com');
        Datacloud.DuplicateResult found = Datacloud.FindDuplicates.findDuplicates(new List<SObject>{ twin })[0].getDuplicateResults()[0];
        Assert.areEqual('Standard_Contact_Duplicate_Rule', found.getDuplicateRule());
        Assert.areEqual(1, found.getMatchResults()[0].getSize());
        Database.DMLOptions options = new Database.DMLOptions();
        options.DuplicateRuleHeader.allowSave = true;
        Assert.isTrue(Database.insert(twin, options).isSuccess());
        SObject set0 = Database.query('SELECT RecordCount, DuplicateRule.DeveloperName FROM DuplicateRecordSet')[0];
        Assert.areEqual(2, set0.get('RecordCount'));
        Assert.areEqual('Standard_Contact_Duplicate_Rule', set0.getSObject('DuplicateRule').get('DeveloperName'));
    }

    @IsTest
    static void duplicateRecordSets() {
        Assert.isFalse(Database.insert(new DuplicateRecordSet(), false).isSuccess());
        SObject s = new DuplicateRecordSet();
        s.put('DuplicateRuleId', Database.query('SELECT Id FROM DuplicateRule LIMIT 1')[0].Id);
        insert s;
        Assert.areEqual(0, [SELECT RecordCount FROM DuplicateRecordSet].RecordCount);
        Assert.isTrue([SELECT Name FROM DuplicateRecordSet].Name.startsWith('DRS-'));
        Account a = new Account(Name = 'a');
        insert a;
        DuplicateRecordItem item = new DuplicateRecordItem(DuplicateRecordSetId = s.Id, RecordId = a.Id);
        insert item;
        Assert.areEqual(1, [SELECT RecordCount FROM DuplicateRecordSet].RecordCount);
        Assert.isFalse(Database.insert(new DuplicateRecordItem(DuplicateRecordSetId = s.Id, RecordId = a.Id), false).isSuccess());
        Assert.isFalse(Database.insert(new DuplicateRecordItem(DuplicateRecordSetId = s.Id), false).isSuccess());
        delete item;
        Assert.areEqual(0, [SELECT RecordCount FROM DuplicateRecordSet].RecordCount);
        List<Database.SaveResult> both = Database.insert(new List<DuplicateRecordItem>{ new DuplicateRecordItem(DuplicateRecordSetId = s.Id, RecordId = a.Id), new DuplicateRecordItem(DuplicateRecordSetId = s.Id, RecordId = a.Id) }, false);
        Assert.isTrue(both[0].isSuccess());
        Assert.isFalse(both[1].isSuccess());
        delete s;
        Assert.areEqual(0, [SELECT COUNT() FROM DuplicateRecordItem]);
    }

    static String failure(String soql) {
        try {
            if (soql.startsWith('SELECT COUNT()')) Database.countQuery(soql);
            else Database.query(soql);
        } catch (QueryException e) {
            return e.getMessage();
        }
        return '';
    }

    @IsTest
    static void unknownSoqlNames() {
        Assert.isTrue(failure('SELECT Id FROM NoSuchThing__c').startsWith('sObject type \'NoSuchThing__c\' is not supported.'));
        Assert.isTrue(failure('SELECT COUNT() FROM DummyObject').contains('DummyObject'));
        for (String q : new List<String>{
            'SELECT Foo FROM Account', 'SELECT Id FROM Account WHERE Foo = 1', 'SELECT Id FROM Account ORDER BY Foo DESC',
            'SELECT COUNT() FROM Account WHERE Foo IN (1)', 'SELECT COUNT(Id) FROM Account GROUP BY Foo', 'SELECT Foo FROM Filter7Target__c'
        }) {
            Assert.isTrue(failure(q).startsWith('No such column \'Foo\''), q);
        }
        try {
            Database.countQueryWithBinds('SELECT COUNT() FROM Account WHERE Foo = :x', new Map<String, Object>{ 'x' => 1 }, AccessLevel.SYSTEM_MODE);
            Assert.fail('expected QueryException');
        } catch (QueryException e) {
            Assert.isTrue(e.getMessage().contains('Foo'));
        }
        Assert.areEqual('', failure('SELECT Id, Owner.Name, toLabel(Industry), (SELECT Id FROM Contacts) FROM Account WHERE Id IN (SELECT AccountId FROM Contact WHERE Title = \'Foo = 1\') AND Name NOT IN (\'a\') ORDER BY Name NULLS LAST'));
        Assert.areEqual('', failure('SELECT Industry i, COUNT(Id) n FROM Account GROUP BY Industry ORDER BY COUNT(Id)'));
        Assert.areEqual('', failure('SELECT FIELDS(STANDARD) FROM Account'));
    }
}
