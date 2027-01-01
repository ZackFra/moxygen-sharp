@IsTest
private class P2ObjFormulaBlank {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'w');
        Assert.areEqual(0, [SELECT Total__c FROM Widget__c].Total__c, '0 ;; [SELECT Total__c FROM Widget__c].Total__c');
    }
}
