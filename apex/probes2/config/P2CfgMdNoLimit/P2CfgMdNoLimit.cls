@IsTest
private class P2CfgMdNoLimit {
    @IsTest
    static void check() {
        List<Conf__mdt> l = [SELECT Val__c FROM Conf__mdt];
        Assert.areEqual(0, Limits.getQueries(), '0 ;; Limits.getQueries()');
    }
}
