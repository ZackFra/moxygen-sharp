@IsTest
private class P2CfgMdOrder {
    @IsTest
    static void check() {
        Assert.areEqual('Two', [SELECT DeveloperName, Num__c FROM Conf__mdt ORDER BY Num__c DESC LIMIT 1].DeveloperName, '\'Two\' ;; [SELECT DeveloperName, Num__c FROM Conf__mdt ORDER BY Num__c DESC LIMIT 1].DeveloperName');
    }
}
