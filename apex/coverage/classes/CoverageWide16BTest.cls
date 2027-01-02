@IsTest
private class CoverageWide16BTest {
    static String err(String soql) {
        try { Database.query(soql); } catch (QueryException e) { return e.getMessage(); }
        return 'ok';
    }

    @IsTest
    static void callerKeepsOwnFields() {
        Wide16B__c r = new Wide16B__c(Name = 'a');
        insert r;
        Assert.isNotNull(r.Id);
        Assert.isNull(r.T__c);
        Assert.isNull(r.N__c);
        Assert.isNull(r.Seq__c);
        r.Name = 'b';
        update r;
        Wide16B__c s = [SELECT T__c, N__c, Seq__c FROM Wide16B__c WHERE Id = :r.Id];
        Assert.areEqual('hi', s.T__c);
        Assert.areEqual(7, s.N__c);
        Assert.isNotNull(s.Seq__c);

        Wide16B__c u = new Wide16B__c(Name = 'u', X__c = 'k');
        upsert u X__c;
        Assert.isNull(u.T__c);
    }

    @IsTest
    static void externalIdReferenceStays() {
        Wide16B__c p = new Wide16B__c(Name = 'p', X__c = 'k');
        insert p;
        Wide16B__c r = new Wide16B__c(Name = 'a', L__r = new Wide16B__c(X__c = 'k'));
        insert r;
        Assert.isNull(r.L__c);
        Assert.areEqual('k', r.L__r.X__c);
        Assert.areEqual(p.Id, [SELECT L__c FROM Wide16B__c WHERE Id = :r.Id].L__c);
    }

    @IsTest
    static void formulaValuesAreHeld() {
        Wide16B__c r = new Wide16B__c(Name = 'a', N__c = 3);
        Assert.isNull(r.F__c);
        Assert.isNull(r.FT__c);
        Assert.areEqual(false, r.FC__c);
        insert r;
        Assert.isNull(r.get('F__c'));

        Wide16B__c s = [SELECT N__c, F__c FROM Wide16B__c WHERE Id = :r.Id];
        s.N__c = 10;
        Assert.areEqual(6, s.F__c);
        Assert.areEqual(6, s.clone().F__c);
        try { s.get('FT__c'); Assert.fail(); } catch (SObjectException e) {
            Assert.areEqual('SObject row was retrieved via SOQL without querying the requested field: Wide16B__c.FT__c', e.getMessage());
        }

        Wide16B__c j = (Wide16B__c) JSON.deserialize('{"F__c":5,"N__c":1}', Wide16B__c.class);
        Assert.areEqual(5, j.F__c);
    }

    @IsTest
    static void multiSelectStoredInOrder() {
        Wide16B__c r = new Wide16B__c(Name = 'a', MP__c = 'z;c;a;y');
        insert r;
        Assert.areEqual('z;c;a;y', r.MP__c);
        Assert.areEqual('a;c;z;y', [SELECT MP__c FROM Wide16B__c WHERE Id = :r.Id].MP__c);
    }

    @IsTest
    static void aggregatesFollowPicklistOrder() {
        insert new List<Wide16B__c>{ new Wide16B__c(Pk__c = 'Blue'), new Wide16B__c(Pk__c = 'Red'), new Wide16B__c(Pk__c = 'Green') };
        AggregateResult a = [SELECT MIN(Pk__c) lo, MAX(Pk__c) hi FROM Wide16B__c];
        Assert.areEqual('Red', a.get('lo'));
        Assert.areEqual('Green', a.get('hi'));
        List<AggregateResult> g = [SELECT Pk__c p FROM Wide16B__c GROUP BY Pk__c ORDER BY Pk__c];
        Assert.areEqual('Red', g[0].get('p'));
        Assert.areEqual('Green', g[2].get('p'));
    }

    @IsTest
    static void syntaxErrors() {
        Assert.areEqual('unexpected token: \'<EOF>\'', err(''));
        Assert.areEqual('unexpected token: \'<EOF>\'', err('SELECT Id FROM Account WHERE'));
        Assert.areEqual('unexpected token: \'SELECT FROM\'', err('SELECT FROM Account'));
        Assert.areEqual('unexpected token: \'abc\'', err('SELECT Id FROM Account WHERE Name = abc'));
        Assert.areEqual('unexpected token: \'Name IN ()\'', err('SELECT Id FROM Account WHERE Name IN ()'));
        Assert.areEqual('unexpected token: \'OR\'', err('SELECT Id FROM Account WHERE Name = \'a\' AND Name = \'b\' OR Name = \'c\''));
        Assert.areEqual('unexpected token: \'NOT\'', err('SELECT Id FROM Account WHERE Name = \'a\' AND NOT (Name = \'b\')'));
        Assert.areEqual('unexpected token: \'WHERE\'', err('SELECT Id FROM Account WHERE Name = \'a\' WHERE Name = \'b\''));
        Assert.areEqual('ok', err('SELECT Id FROM Account WHERE (Name = \'a\' AND Name = \'b\') OR (NOT Name = \'c\') OR Name NOT IN (\'d\')'));
        Assert.areEqual('duplicate field selected: Id', err('SELECT Id, Id FROM Account'));
        Assert.areEqual('Limit must be a non-negative value', err('SELECT Id FROM Account LIMIT -1'));
    }

    @IsTest
    static void filterErrors() {
        Assert.areEqual('value of filter criterion for field \'NumberOfEmployees\' must be of type integer and should not be enclosed in quotes', err('SELECT Id FROM Account WHERE NumberOfEmployees = \'x\''));
        Assert.areEqual('value of filter criterion for field \'N__c\' must be of type double and should not be enclosed in quotes', err('SELECT Id FROM Wide16B__c WHERE N__c IN (\'1\')'));
        Assert.areEqual('value of filter criterion for field \'Name\' must be of type string and should be enclosed in quotes', err('SELECT Id FROM Account WHERE Name LIKE 5'));
        Assert.areEqual('field \'Description\' can not be filtered in a query call', err('SELECT Id FROM Account WHERE Description = \'a\''));
        Assert.areEqual('includes or excludes operator only valid on multipicklist field', err('SELECT Id FROM Account WHERE Industry INCLUDES (\'Banking\')'));
        Assert.areEqual('field Name does not support date function CALENDAR_YEAR', err('SELECT Id FROM Account WHERE CALENDAR_YEAR(Name) = 1'));
        Assert.areEqual('Semi join sub-selects are not allowed with the \'OR\' operator', err('SELECT Id FROM Account WHERE Name = \'a\' OR Id IN (SELECT AccountId FROM Contact)'));
        Assert.areEqual('ok', err('SELECT Id FROM Account WHERE Name = \'a\' AND Id IN (SELECT AccountId FROM Contact WHERE LastName = \'x\' OR LastName = \'y\')'));
    }

    @IsTest
    static void aggregateAndBindErrors() {
        Assert.areEqual('use countQuery() for [select count()...] queries', err('SELECT COUNT() FROM Account'));
        try { Database.countQuery('SELECT Id FROM Account'); Assert.fail(); } catch (QueryException e) {
            Assert.areEqual('Use query() for non-count queries', e.getMessage());
        }
        Assert.areEqual('Field must be grouped or aggregated: Name', err('SELECT Name, COUNT(Id) FROM Account GROUP BY Industry'));
        Assert.areEqual('unexpected token: \'HAVING\'', err('SELECT COUNT(Id) FROM Account HAVING COUNT(Id) > 1'));
        Assert.isTrue(err('SELECT Industry, COUNT(Id) n FROM Account GROUP BY Industry HAVING n > 1').startsWith('No such column \'n\''));
        Assert.areEqual('field Industry does not support aggregate operator SUM', err('SELECT SUM(Industry) FROM Account'));
        insert new Account(Name = 'Bound');
        Assert.areEqual('Variable does not exist: missing', err('SELECT Id FROM Account WHERE Name = :missing'));
        try { Database.queryWithBinds('SELECT Id FROM Account WHERE Name = :k', new Map<String, Object>(), AccessLevel.SYSTEM_MODE); Assert.fail(); } catch (QueryException e) {
            Assert.areEqual('Key \'k\' does not exist in the bindMap', e.getMessage());
        }
    }
}
