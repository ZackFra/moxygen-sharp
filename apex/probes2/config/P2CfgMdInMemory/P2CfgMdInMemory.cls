@IsTest
private class P2CfgMdInMemory {
    @IsTest
    static void check() {
        Conf__mdt c = new Conf__mdt(DeveloperName = 'Mem', Val__c = 'v');
        Assert.areEqual('v', c.Val__c, '\'v\' ;; c.Val__c');
    }
}
