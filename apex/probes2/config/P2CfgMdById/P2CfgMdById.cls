@IsTest
private class P2CfgMdById {
    @IsTest
    static void check() {
        Id i = [SELECT Id FROM Conf__mdt WHERE DeveloperName = 'Two'].Id;
        Assert.areEqual('dos', Conf__mdt.getInstance(i).Val__c, '\'dos\' ;; Conf__mdt.getInstance(i).Val__c');
    }
}
