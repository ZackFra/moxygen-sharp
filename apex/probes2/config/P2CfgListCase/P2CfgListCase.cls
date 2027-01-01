@IsTest
private class P2CfgListCase {
    @IsTest
    static void check() {
        insert new Lst__c(Name = 'Key', Val__c = 'v1');
        Assert.areEqual('v1', Lst__c.getValues('Key').Val__c, '\'v1\' ;; Lst__c.getValues(\'Key\').Val__c');
        Assert.isNull(Lst__c.getValues('KEY'), 'Lst__c.getValues(\'KEY\')');
    }
}
