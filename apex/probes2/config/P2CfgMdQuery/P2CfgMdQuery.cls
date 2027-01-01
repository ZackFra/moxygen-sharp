@IsTest
private class P2CfgMdQuery {
    @IsTest
    static void check() {
        Assert.areEqual(2, [SELECT COUNT() FROM Conf__mdt], '2 ;; [SELECT COUNT() FROM Conf__mdt]');
        Assert.areEqual('uno', [SELECT Val__c FROM Conf__mdt WHERE DeveloperName = 'One'].Val__c, '\'uno\' ;; [SELECT Val__c FROM Conf__mdt WHERE DeveloperName = \'One\'].Val__c');
    }
}
