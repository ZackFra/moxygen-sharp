@IsTest
private class P2ObjCrud {
    @IsTest
    static void check() {
        Widget__c w = new Widget__c(Name = 'w', Qty__c = 2.5, Price__c = 9.99, Made__c = Date.newInstance(2024, 1, 2), Seen__c = Datetime.newInstanceGmt(2024, 1, 2, 3, 4, 5), Notes__c = 'n'.repeat(1000), Ratio__c = 12.5);
        insert w;
        Widget__c r = [SELECT Qty__c, Price__c, Made__c, Seen__c, Notes__c, Ratio__c FROM Widget__c];
        Assert.areEqual(2.5, r.Qty__c, '2.5 ;; r.Qty__c');
        Assert.areEqual(9.99, r.Price__c, '9.99 ;; r.Price__c');
        Assert.areEqual(Date.newInstance(2024, 1, 2), r.Made__c, 'Date.newInstance(2024, 1, 2) ;; r.Made__c');
        Assert.areEqual(Datetime.newInstanceGmt(2024, 1, 2, 3, 4, 5), r.Seen__c, 'Datetime.newInstanceGmt(2024, 1, 2, 3, 4, 5) ;; r.Seen__c');
        Assert.areEqual(1000, r.Notes__c.length(), '1000 ;; r.Notes__c.length()');
        Assert.areEqual(12.5, r.Ratio__c, '12.5 ;; r.Ratio__c');
    }
}
