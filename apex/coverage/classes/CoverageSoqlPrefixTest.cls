@IsTest
private class CoverageSoqlPrefixTest {
    @IsTest
    static void fieldsPrefixedByKeywords() {
        insert new CoveragePrefix__c(Name = 'a', MaxRows__c = 5, Notes__c = 2);
        CoveragePrefix__c row = [SELECT MaxRows__c, MinRows__c, SumRows__c, AvgRows__c, CountRows__c, TypeOfRow__c, Day_Only__c, Notes__c FROM CoveragePrefix__c WHERE Notes__c = 2 AND Day_Only__c = null AND NOT MaxRows__c = 1 ORDER BY MaxRows__c DESC];
        Assert.areEqual(5, row.MaxRows__c);
        Assert.areEqual(1, Database.query('SELECT Id, MaxRows__c FROM CoveragePrefix__c').size());
        Assert.areEqual(1, [SELECT COUNT() FROM CoveragePrefix__c]);
        AggregateResult agg = [SELECT MAX(MaxRows__c) top FROM CoveragePrefix__c];
        Assert.areEqual(5, agg.get('top'));
    }

    @IsTest
    static void spacingBindsAndDynamicAggregates() {
        insert new List<CoveragePrefix__c>{ new CoveragePrefix__c(Name = 'a'), new CoveragePrefix__c(Name = 'b') };
        Assert.areEqual(2, Database.query('SELECT Id FROM CoveragePrefix__c WHERE ( Name = \'a\' ) OR (Name = \'b\' )').size());
        Integer n = 3;
        Assert.areEqual(1, [SELECT Id FROM CoveragePrefix__c LIMIT :n - 2].size());
        Assert.areEqual(1, [SELECT Id FROM CoveragePrefix__c LIMIT :Math.max(n, 2) - 2].size());
        List<SObject> rows = Database.queryWithBinds('SELECT Name, COUNT(Id) c FROM CoveragePrefix__c WHERE Name = :n GROUP BY Name', new Map<String, Object>{ 'n' => 'a' }, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(1, rows.size());
        Assert.areEqual('a', rows[0].get('Name'));
    }
}
