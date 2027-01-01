@IsTest
private class P2ObjRollupDelete {
    @IsTest
    static void check() {
        Widget__c w = new Widget__c(Name = 'w');
        insert w;
        WidgetLine__c l = new WidgetLine__c(Name = '1', W__c = w.Id, Amt__c = 5);
        insert l;
        delete l;
        Assert.areEqual(0, [SELECT Cnt__c FROM Widget__c].Cnt__c, '0 ;; [SELECT Cnt__c FROM Widget__c].Cnt__c');
    }
}
