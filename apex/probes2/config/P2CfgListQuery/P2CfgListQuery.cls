@IsTest
private class P2CfgListQuery {
    @IsTest
    static void check() {
        insert new Lst__c(Name = 'k', Val__c = 'v1');
        Assert.areEqual('v1', [SELECT Val__c FROM Lst__c WHERE Name = 'k'].Val__c, '\'v1\' ;; [SELECT Val__c FROM Lst__c WHERE Name = \'k\'].Val__c');
        delete Lst__c.getValues('k');
        Assert.isNull(Lst__c.getValues('k'), 'Lst__c.getValues(\'k\')');
    }
}
