@IsTest
private class P2CfgListGet {
    @IsTest
    static void check() {
        insert new List<Lst__c>{new Lst__c(Name = 'k1', Val__c = 'v1'), new Lst__c(Name = 'k2', Val__c = 'v2')};
        Assert.areEqual('v1', Lst__c.getInstance('k1').Val__c, '\'v1\' ;; Lst__c.getInstance(\'k1\').Val__c');
        Assert.areEqual('v2', Lst__c.getValues('k2').Val__c, '\'v2\' ;; Lst__c.getValues(\'k2\').Val__c');
        Assert.areEqual(2, Lst__c.getAll().size(), '2 ;; Lst__c.getAll().size()');
        Assert.isNull(Lst__c.getInstance('nope'), 'Lst__c.getInstance(\'nope\')');
    }
}
