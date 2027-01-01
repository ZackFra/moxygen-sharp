@IsTest
private class P2ObjRollup {
    @IsTest
    static void check() {
        Widget__c w = new Widget__c(Name = 'w');
        insert w;
        insert new List<WidgetLine__c>{new WidgetLine__c(Name = '1', W__c = w.Id, Amt__c = 5), new WidgetLine__c(Name = '2', W__c = w.Id, Amt__c = 7)};
        Widget__c r = [SELECT Cnt__c, Total__c, Peak__c FROM Widget__c];
        Assert.areEqual(2, r.Cnt__c, '2 ;; r.Cnt__c');
        Assert.areEqual(12, r.Total__c, '12 ;; r.Total__c');
        Assert.areEqual(7, r.Peak__c, '7 ;; r.Peak__c');
    }
}
