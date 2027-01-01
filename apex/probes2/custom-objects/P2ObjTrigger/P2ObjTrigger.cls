@IsTest
private class P2ObjTrigger {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'w');
        Assert.areEqual(42, [SELECT Qty__c FROM Widget__c].Qty__c, '42 ;; [SELECT Qty__c FROM Widget__c].Qty__c');
    }
}
