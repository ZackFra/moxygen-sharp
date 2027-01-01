@IsTest
private class P2CfgListCase {
    @IsTest
    static void check() {
        insert new Lst__c(Name = 'Key', Val__c = 'v1');
        Assert.areEqual('v1', Lst__c.getValues('KEY').Val__c, '\'v1\' ;; Lst__c.getValues(\'KEY\').Val__c');
    }
}
