@IsTest
private class CoverageSoqlCompatTest {
    static List<Account> seed() {
        Account a = new Account(Name = 'Alpha', Industry = 'Tech', NumberOfEmployees = 10);
        Account b = new Account(Name = 'Beta', Industry = 'Tech', NumberOfEmployees = 20);
        Account c = new Account(Name = 'Gamma', Industry = 'Finance');
        List<Account> accounts = new List<Account>{a, b, c};
        insert accounts;
        insert new List<Contact>{
            new Contact(LastName = 'Ann', AccountId = a.Id, Title = 'X'),
            new Contact(LastName = 'Bob', AccountId = a.Id, Title = 'Y'),
            new Contact(LastName = 'Cid', AccountId = b.Id, Title = 'X'),
            new Contact(LastName = 'Dan', Title = 'Z')
        };
        return accounts;
    }

    @IsTest
    static void fieldsFunction() {
        seed();
        Account r = [SELECT FIELDS(STANDARD) FROM Account WHERE Industry = 'Finance'];
        Assert.areEqual('Finance', r.Industry);
        Assert.areEqual(3, Database.query('SELECT FIELDS(STANDARD) FROM Account').size());
        insert new CoverageNode__c(Name = 'n', Weight__c = 3);
        CoverageNode__c node = [SELECT Weight__c, FIELDS(STANDARD) FROM CoverageNode__c LIMIT 10];
        Assert.areEqual('n', node.Name);
        Assert.areEqual(3, node.Weight__c);
        Boolean custom = false;
        try { Database.query('SELECT FIELDS(CUSTOM) FROM CoverageNode__c LIMIT 10'); } catch (QueryException e) { custom = true; }
        Assert.isTrue(custom);
        Boolean thrown = false;
        try { Database.query('SELECT FIELDS(ALL) FROM Account LIMIT 200'); } catch (QueryException e) { thrown = true; }
        Assert.isTrue(thrown);
        thrown = false;
        try { Database.query('SELECT NoSuchField__c FROM Account'); } catch (QueryException e) { thrown = true; }
        Assert.isTrue(thrown);
    }

    @IsTest
    static void aggregates() {
        seed();
        AggregateResult r = [SELECT COUNT(Id) i, COUNT(NumberOfEmployees) n FROM Account];
        Assert.areEqual(3, r.get('i'));
        Assert.areEqual(2, r.get('n'));
        List<AggregateResult> top = [SELECT Industry, COUNT(Id) n FROM Account GROUP BY Industry ORDER BY COUNT(Id) DESC LIMIT 1];
        Assert.areEqual('Tech', top[0].get('Industry'));
        List<AggregateResult> byParent = [SELECT Account.Industry ind, COUNT(Id) n FROM Contact WHERE AccountId != null GROUP BY Account.Industry];
        Assert.areEqual('Tech', byParent[0].get('ind'));
        Assert.areEqual(3, byParent[0].get('n'));
        List<AggregateResult> withNull = [SELECT Account.Industry, COUNT(Id) n FROM Contact GROUP BY Account.Industry HAVING COUNT(Id) = 1];
        Assert.areEqual(1, withNull.size());
        Assert.isNull(withNull[0].get('Industry'));
    }

    @IsTest
    static void rollupAndCube() {
        seed();
        Assert.areEqual(3, [SELECT Industry, COUNT(Id) n FROM Account GROUP BY ROLLUP(Industry)].size());
        Assert.areEqual(8, [SELECT AccountId, Title, COUNT(Id) FROM Contact WHERE AccountId != null GROUP BY CUBE(AccountId, Title)].size());
        List<AggregateResult> r = [SELECT Industry, GROUPING(Industry) g, COUNT(Id) n FROM Account GROUP BY ROLLUP(Industry) HAVING GROUPING(Industry) = 1];
        Assert.areEqual(1, r.size());
        Assert.areEqual(1, r[0].get('g'));
        Assert.areEqual(3, r[0].get('n'));
        Assert.isNull(r[0].get('Industry'));
    }

    @IsTest
    static void literalsAliasesAndBinds() {
        List<Account> accounts = seed();
        insert new List<Opportunity>{
            new Opportunity(Name = 'o1', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 1, 15)),
            new Opportunity(Name = 'o2', StageName = 'Prospecting', CloseDate = Date.newInstance(2021, 5, 10))
        };
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity WHERE CloseDate >= 2020-01-15 AND CloseDate < 2021-01-01]);
        insert new Opportunity(Name = 'o3', StageName = 'Prospecting', CloseDate = Date.today());
        insert new Opportunity(Name = 'o4', StageName = 'Prospecting', CloseDate = Date.today().addDays(1));
        Assert.areEqual('o4', [SELECT Name FROM Opportunity WHERE CloseDate = NEXT_90_DAYS].Name);
        Assert.areEqual(3, [SELECT COUNT() FROM Account WHERE CreatedDate > 2000-01-01T00:00:00Z AND CreatedDate < 2100-01-01T00:00:00+01:00]);
        Assert.areEqual(2, [SELECT a.Name FROM Account a WHERE a.Industry = 'Tech'].size());
        List<Account> bound = new List<Account>{accounts[1]};
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE AccountId IN :bound]);
        insert new List<Contact>{new Contact(LastName = 'a_b'), new Contact(LastName = 'axb')};
        String escaped = 'a\\_b';
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE LastName LIKE :escaped]);
    }

    @IsTest
    static void relationships() {
        List<Account> accounts = seed();
        accounts[1].ParentId = accounts[0].Id;
        update accounts[1];
        Assert.areEqual(3, [SELECT COUNT() FROM Contact WHERE Account.Industry = 'Tech']);
        Assert.areEqual('Dan', [SELECT LastName FROM Contact WHERE Account.Name = null].LastName);
        Assert.areEqual(3, [SELECT COUNT() FROM Contact WHERE Account.Parent.Name = null]);
        List<Contact> ordered = [SELECT LastName FROM Contact WHERE AccountId != null ORDER BY Account.Name DESC, LastName];
        Assert.areEqual('Cid', ordered[0].LastName);
        Contact c = [SELECT Account.Parent.Industry, Owner.Username FROM Contact WHERE LastName = 'Cid'];
        Assert.areEqual('Tech', c.Account.Parent.Industry);
        Assert.areEqual(UserInfo.getUserName(), c.Owner.Username);
        Account nested = [SELECT Id, (SELECT Id, (SELECT LastName FROM Contacts) FROM ChildAccounts) FROM Account WHERE Id = :accounts[0].Id];
        Assert.areEqual('Cid', nested.ChildAccounts[0].Contacts[0].LastName);
        Account limited = [SELECT Id, (SELECT LastName FROM Contacts ORDER BY LastName DESC LIMIT 1) FROM Account WHERE Id = :accounts[0].Id];
        Assert.areEqual(1, limited.Contacts.size());
        Assert.areEqual('Bob', limited.Contacts[0].LastName);
    }

    @IsTest
    static void assignRelationship() {
        insert new CoverageNode__c(Name = 'root', Key__c = 'R', Weight__c = 5);
        CoverageNode__c child = new CoverageNode__c(Name = 'child');
        child.Up__r = new CoverageNode__c(Key__c = 'R');
        insert child;
        CoverageNode__c r = [SELECT Up__r.Weight__c FROM CoverageNode__c WHERE Name = 'child'];
        Assert.areEqual(5, r.Up__r.Weight__c);
        Account a = new Account(Name = 'Keyed', StdCode__c = 'K1');
        insert a;
        Contact c = new Contact(LastName = 'Linked', Account = new Account(StdCode__c = 'K1'));
        insert c;
        Assert.areEqual(a.Id, [SELECT AccountId FROM Contact WHERE LastName = 'Linked'].AccountId);
        Boolean thrown = false;
        try { insert new CoverageNode__c(Name = 'bad', Up__r = new CoverageNode__c(Key__c = 'missing')); } catch (DmlException e) { thrown = true; }
        Assert.isTrue(thrown);
    }

    @IsTest
    static void sosl() {
        List<Account> accounts = seed();
        Test.setFixedSearchResults(new List<Id>{accounts[0].Id, accounts[1].Id, accounts[2].Id});
        String ind = 'Finance';
        List<List<SObject>> r = [FIND 'x1' RETURNING Account(Id WHERE Industry = :ind)];
        Assert.areEqual(accounts[2].Id, r[0][0].Id);
        r = [FIND 'x1' RETURNING Account(Industry ORDER BY Name DESC LIMIT 1 OFFSET 1)];
        Assert.areEqual(accounts[1].Id, r[0][0].Id);
        Assert.areEqual(1, [FIND 'x1' RETURNING Account(Id) LIMIT 1][0].size());
        List<Account> typed = [FIND 'x1' RETURNING Account(Id)][0];
        Assert.areEqual(3, typed.size());
        Assert.areEqual(1, Search.query('FIND {x1} RETURNING Account(Id WHERE Industry = :ind)', AccessLevel.USER_MODE)[0].size());
        Search.SearchResults found = Search.find('FIND {x1} IN ALL FIELDS RETURNING Account(Id)');
        Assert.areEqual(3, found.get('Account').size());
        Assert.areEqual(accounts[0].Id, found.get('Account')[0].getSObject().Id);
    }
}
