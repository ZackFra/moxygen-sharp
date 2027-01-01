@IsTest
private class P2ObjFormula {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'w', Qty__c = 11);
        Widget__c r = [SELECT Total__c, Big__c, Label__c FROM Widget__c];
        Assert.areEqual(22, r.Total__c, '22 ;; r.Total__c');
        Assert.isTrue(r.Big__c, 'r.Big__c');
        Assert.areEqual('w-x', r.Label__c, '\'w-x\' ;; r.Label__c');
    }
}
