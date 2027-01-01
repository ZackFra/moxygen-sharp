@IsTest
private class P2ObjCascade {
    @IsTest
    static void check() {
        Widget__c w = new Widget__c(Name = 'w');
        insert w;
        insert new WidgetLine__c(Name = '1', W__c = w.Id);
        delete w;
        Assert.areEqual(0, [SELECT COUNT() FROM WidgetLine__c], '0 ;; [SELECT COUNT() FROM WidgetLine__c]');
    }
}
