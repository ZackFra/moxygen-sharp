@IsTest
private class P2CfgMdTyped {
    @IsTest
    static void check() {
        Conf__mdt c = [SELECT Num__c, On__c, QualifiedApiName FROM Conf__mdt WHERE On__c = true];
        Assert.areEqual(5, c.Num__c, '5 ;; c.Num__c');
        Assert.areEqual('One', c.QualifiedApiName, '\'One\' ;; c.QualifiedApiName');
    }
}
