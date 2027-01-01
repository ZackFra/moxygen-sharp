@IsTest
private class P2ObjNumDefault {
    @IsTest
    static void check() {
        insert new Tick__c(Req__c = 'r');
        Assert.areEqual(7, [SELECT Qty__c FROM Tick__c].Qty__c, '7 ;; [SELECT Qty__c FROM Tick__c].Qty__c');
    }
}
