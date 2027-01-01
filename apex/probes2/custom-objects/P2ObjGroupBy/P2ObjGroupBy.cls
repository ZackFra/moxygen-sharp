@IsTest
private class P2ObjGroupBy {
    @IsTest
    static void check() {
        insert new List<Widget__c>{new Widget__c(Name = 'a', Stage__c = 'Mid', Qty__c = 2), new Widget__c(Name = 'b', Stage__c = 'Mid', Qty__c = 3)};
        AggregateResult r = [SELECT Stage__c, SUM(Qty__c) s FROM Widget__c GROUP BY Stage__c];
        Assert.areEqual('Mid', r.get('Stage__c'), '\'Mid\' ;; r.get(\'Stage__c\')');
        Assert.areEqual(5, ((Decimal) r.get('s')).intValue(), '5 ;; ((Decimal) r.get(\'s\')).intValue()');
    }
}
