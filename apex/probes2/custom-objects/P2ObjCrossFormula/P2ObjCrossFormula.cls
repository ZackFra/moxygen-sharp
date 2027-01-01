@IsTest
private class P2ObjCrossFormula {
    @IsTest
    static void check() {
        Widget__c w = new Widget__c(Name = 'w', Qty__c = 5);
        insert w;
        insert new WidgetLine__c(Name = '1', W__c = w.Id);
        Assert.areEqual(6, [SELECT WQty__c FROM WidgetLine__c].WQty__c, '6 ;; [SELECT WQty__c FROM WidgetLine__c].WQty__c');
    }
}
