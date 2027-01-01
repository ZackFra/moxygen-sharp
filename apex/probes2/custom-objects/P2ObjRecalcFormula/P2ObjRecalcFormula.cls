@IsTest
private class P2ObjRecalcFormula {
    @IsTest
    static void check() {
        Widget__c w = new Widget__c(Name = 'w', Qty__c = 4);
        Formula.recalculateFormulas(new List<Widget__c>{w});
        Assert.areEqual(8, w.Total__c, '8 ;; w.Total__c');
    }
}
