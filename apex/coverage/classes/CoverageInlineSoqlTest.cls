@IsTest
private class CoverageInlineSoqlTest {
    static List<Account> seed() {
        List<Account> rows = new List<Account>{
            new Account(Name = 'Soql A Triggered'),
            new Account(Name = 'Soql B Triggered'),
            new Account(Name = 'Soql C Triggered')
        };
        insert rows;
        return rows;
    }

    static String foo() {
        return 'Soql B Triggered';
    }

    static Integer countRows(List<Account> rows) {
        return rows.size();
    }

    static Integer countAny(List<SObject> rows) {
        return rows.size();
    }

    static String nameOf(Account row) {
        return row.Name;
    }

    static List<Account> allRows() {
        return [SELECT Id, Name FROM Account WHERE Name LIKE 'Soql %' ORDER BY Name];
    }

    static Account firstRow() {
        return [SELECT Id, Name FROM Account WHERE Name LIKE 'Soql %' ORDER BY Name LIMIT 1];
    }

    @IsTest
    static void queryLocatorAcceptsInlineQuery() {
        List<Account> rows = seed();
        Database.QueryLocator locator = Database.getQueryLocator([SELECT Id, Name FROM Account WHERE Name LIKE 'Soql %' ORDER BY Name]);
        Assert.isTrue(locator.getQuery().contains('FROM Account'), 'locator keeps query');
        Database.QueryLocatorIterator it = locator.iterator();
        Assert.isTrue(it.hasNext(), 'has rows');
        Account first = (Account) it.next();
        Assert.areEqual('Soql A Triggered', first.Name, 'first row');

        Id x = rows[1].Id;
        Database.QueryLocator bound = Database.getQueryLocator([SELECT Id, Name FROM Account WHERE Id = :x]);
        x = rows[2].Id;
        Database.QueryLocatorIterator boundIt = bound.iterator();
        Assert.areEqual('Soql B Triggered', ((Account) boundIt.next()).Name, 'bind captured at creation');
        Assert.isFalse(boundIt.hasNext(), 'only one row');

        Database.QueryLocator leveled = Database.getQueryLocator([SELECT Id FROM Account WHERE Id = :x], AccessLevel.USER_MODE);
        Assert.isTrue(leveled.iterator().hasNext(), 'inline with access level');
    }

    @IsTest
    static void batchRunsWithInlineLocator() {
        List<Account> rows = seed();
        Test.startTest();
        Database.executeBatch(new CoverageInlineSoqlBatch(new Set<Id>{ rows[0].Id, rows[2].Id }));
        Test.stopTest();
        Assert.areEqual(2, [SELECT COUNT() FROM Account WHERE Phone = 'Inline'], 'batch scope');
    }

    @IsTest
    static void dynamicQueriesAcceptAccessLevel() {
        seed();
        String q = 'SELECT Id FROM Account WHERE Name LIKE \'Soql %\'';
        List<Account> found = Database.query(q, AccessLevel.USER_MODE);
        Assert.areEqual(3, found.size(), 'query with access level');
        List<SObject> qualified = Database.query(q, System.AccessLevel.SYSTEM_MODE);
        Assert.areEqual(3, qualified.size(), 'qualified access level');
        Database.QueryLocator locator = Database.getQueryLocator(q, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(q, locator.getQuery(), 'locator query');
        Assert.isTrue(locator.iterator().hasNext(), 'locator rows');
        AccessLevel level = AccessLevel.USER_MODE;
        Assert.areEqual(3, Database.query(q, level).size(), 'access level variable');
        Assert.areEqual(3, Database.countQuery('SELECT COUNT() FROM Account WHERE Name LIKE \'Soql %\'', level), 'count with level');
    }

    @IsTest
    static void fieldAccessOnInlineQuery() {
        List<Account> rows = seed();
        Id x = rows[0].Id;
        Assert.areEqual('Soql A Triggered', [SELECT Name FROM Account WHERE Id = :x].Name, 'name');
        Id found = [SELECT Name FROM Account WHERE Id = :x].Id;
        Assert.areEqual(x, found, 'id');
        String upper = [SELECT Name FROM Account WHERE Id = :x].Name.toUpperCase();
        Assert.areEqual('SOQL A TRIGGERED', upper, 'chained');
        Assert.areEqual('Soql A Triggered', (String) [SELECT Name FROM Account WHERE Id = :x].get('Name'), 'sobject get');
        Assert.areEqual('Soql A Triggered', [SELECT Name FROM Account WHERE Id = :x LIMIT 1]?.Name, 'safe nav');

        Boolean threw = false;
        try {
            String missing = [SELECT Name FROM Account WHERE Name = 'nobody'].Name;
        } catch (QueryException e) {
            threw = true;
        }
        Assert.isTrue(threw, 'no rows throws');
    }

    @IsTest
    static void listAccessOnInlineQuery() {
        seed();
        Assert.areEqual(3, [SELECT Id FROM Account WHERE Name LIKE 'Soql %'].size(), 'size');
        Assert.isFalse([SELECT Id FROM Account WHERE Name LIKE 'Soql %'].isEmpty(), 'isEmpty');
        Assert.isTrue([SELECT Id FROM Account WHERE Name = 'nobody'].isEmpty(), 'empty');
        Account second = [SELECT Id, Name FROM Account WHERE Name LIKE 'Soql %' ORDER BY Name][1];
        Assert.areEqual('Soql B Triggered', second.Name, 'index');
        Assert.areEqual('Soql C Triggered', [SELECT Name FROM Account WHERE Name LIKE 'Soql %' ORDER BY Name][2].Name, 'index field');
        Assert.areEqual('Soql A Triggered', [SELECT Name FROM Account WHERE Name LIKE 'Soql %' ORDER BY Name].get(0).Name, 'get');
        if ([SELECT Id FROM Account WHERE Name LIKE 'Soql %'].size() > 0) {
            Assert.areEqual(3, [SELECT COUNT(Id) total FROM Account WHERE Name LIKE 'Soql %'][0].get('total'), 'aggregate index');
        } else {
            Assert.fail('expected rows');
        }
    }

    @IsTest
    static void collectionsFromInlineQuery() {
        List<Account> rows = seed();
        Map<Id, Account> byId = new Map<Id, Account>([SELECT Id, Name FROM Account WHERE Name LIKE 'Soql %']);
        Assert.areEqual(3, byId.size(), 'map size');
        Assert.areEqual('Soql B Triggered', byId.get(rows[1].Id).Name, 'map value');
        List<Account> copy = new List<Account>([SELECT Id FROM Account WHERE Name LIKE 'Soql %']);
        Assert.areEqual(3, copy.size(), 'list copy');
        Account[] arrayRows = [SELECT Id FROM Account WHERE Name LIKE 'Soql %'];
        Assert.areEqual(3, arrayRows.size(), 'array');
    }

    @IsTest
    static void soqlForLoops() {
        seed();
        String names = '';
        for (Account a : [SELECT Name FROM Account WHERE Name LIKE 'Soql %' ORDER BY Name]) {
            names += a.Name.substring(5, 6);
        }
        Assert.areEqual('ABC', names, 'row loop');

        Integer batches = 0;
        Integer total = 0;
        for (List<Account> l : [SELECT Name FROM Account WHERE Name LIKE 'Soql %']) {
            batches++;
            total += l.size();
        }
        Assert.areEqual(1, batches, 'one batch');
        Assert.areEqual(3, total, 'batch rows');

        for (Account[] arr : [SELECT Name FROM Account WHERE Name LIKE 'Soql %']) {
            total += arr.size();
        }
        Assert.areEqual(6, total, 'array batch');

        for (List<Account> none : [SELECT Name FROM Account WHERE Name = 'nobody']) {
            Assert.fail('empty query yields no batch');
        }

        for (SObject s : [SELECT Id FROM Account WHERE Name LIKE 'Soql %']) total++;
        Assert.areEqual(9, total, 'sobject loop');
    }

    @IsTest
    static void soqlForLoopBatchesOf200() {
        List<Contact> contacts = new List<Contact>();
        for (Integer i = 0; i < 205; i++) {
            contacts.add(new Contact(LastName = 'Batch' + i));
        }
        insert contacts;
        List<Integer> sizes = new List<Integer>();
        for (List<Contact> chunk : [SELECT Id FROM Contact WHERE LastName LIKE 'Batch%']) {
            sizes.add(chunk.size());
        }
        Assert.areEqual(2, sizes.size(), 'two batches');
        Assert.areEqual(200, sizes[0], 'first batch');
        Assert.areEqual(5, sizes[1], 'second batch');
    }

    @IsTest
    static void queryAsArgumentAndReturn() {
        List<Account> rows = seed();
        Id x = rows[0].Id;
        Assert.areEqual(3, countRows([SELECT Id FROM Account WHERE Name LIKE 'Soql %']), 'list arg');
        Assert.areEqual(3, countAny([SELECT Id FROM Account WHERE Name LIKE 'Soql %']), 'sobject list arg');
        Assert.areEqual('Soql A Triggered', nameOf([SELECT Name FROM Account WHERE Id = :x]), 'single arg');
        Assert.isTrue(JSON.serialize([SELECT Name FROM Account WHERE Id = :x]).contains('Soql A'), 'json arg');
        Assert.areEqual(3, allRows().size(), 'list return');
        Assert.areEqual('Soql A Triggered', firstRow().Name, 'single return');
        Contact c = new Contact(LastName = 'Arg', AccountId = [SELECT Id FROM Account WHERE Id = :x].Id);
        Assert.areEqual(x, c.AccountId, 'constructor arg');
        delete [SELECT Id FROM Account WHERE Id = :x];
        Assert.areEqual(2, [SELECT COUNT() FROM Account WHERE Name LIKE 'Soql %'], 'inline delete');
    }

    @IsTest
    static void bindExpressions() {
        List<Account> rows = seed();
        Account third = [SELECT Name FROM Account WHERE Id = :rows[2].Id];
        Assert.areEqual('Soql C Triggered', third.Name, 'indexer bind');

        Map<Id, Account> ids = new Map<Id, Account>{ rows[0].Id => rows[0], rows[1].Id => rows[1] };
        Assert.areEqual(2, [SELECT Id FROM Account WHERE Id IN :ids.keySet()].size(), 'keySet bind');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Name = :foo()], 'method bind');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Name = :foo().trim() AND Id = :rows.get(1).Id], 'chained bind');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Id = :rows[1 + 1].Id LIMIT :rows.size()], 'limit bind');

        List<String> names = new List<String>{ 'Soql A Triggered' };
        List<Account> single = [SELECT Id FROM Account WHERE Name = :names[0]];
        Assert.areEqual(1, single.size(), 'single indexer');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Name = :(names[0])], 'parenthesized bind');
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE Name = 'a:b' AND Id = :rows[0].Id], 'colon in literal');
    }

    @IsTest
    static void relatedQueryForms() {
        List<Account> rows = seed();
        Id x = rows[0].Id;
        Account dynamicRow = Database.query('SELECT Id, Name FROM Account WHERE Name = \'Soql A Triggered\'', AccessLevel.USER_MODE);
        Assert.areEqual(x, dynamicRow.Id, 'dynamic single');
        Integer total = 0;
        for (List<Account> chunk : Database.query('SELECT Id FROM Account WHERE Name LIKE \'Soql %\'')) {
            total += chunk.size();
        }
        Assert.areEqual(3, total, 'dynamic batches');

        rows.addAll([SELECT Id FROM Account WHERE Id = :x]);
        Assert.areEqual(4, rows.size(), 'addAll');
        Map<Id, SObject> byId = new Map<Id, SObject>([SELECT Id FROM Account WHERE Id = :x]);
        byId.putAll([SELECT Id FROM Account WHERE Name LIKE 'Soql %']);
        Assert.areEqual(3, byId.size(), 'putAll');
        Assert.isTrue(Database.update([SELECT Id, Name FROM Account WHERE Id = :x])[0].isSuccess(), 'database dml');
        update [SELECT Id, Name FROM Account WHERE Id = :x];

        insert new Contact(LastName = 'Sub', AccountId = x);
        List<Account> parents = [SELECT Id FROM Account WHERE Id IN (SELECT AccountId FROM Contact WHERE LastName = :' Sub '.trim())];
        Assert.areEqual(1, parents.size(), 'bind in subquery');
        Integer aggregates = 0;
        for (AggregateResult ar : [SELECT COUNT(Id) c FROM Account WHERE Id = :x]) {
            aggregates++;
        }
        Assert.areEqual(1, aggregates, 'aggregate loop');
    }
}
