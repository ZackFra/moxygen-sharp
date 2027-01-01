@IsTest
private class P2CfgListDup {
    @IsTest
    static void check() {
        insert new Lst__c(Name = 'k', Val__c = 'v1');
        Assert.isFalse(Database.insert(new Lst__c(Name = 'k', Val__c = 'v2'), false).isSuccess(), 'Database.insert(new Lst__c(Name = \'k\', Val__c = \'v2\'), false).isSuccess()');
    }
}
