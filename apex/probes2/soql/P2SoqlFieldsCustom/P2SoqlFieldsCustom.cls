@IsTest
private class P2SoqlFieldsCustom {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'w', Qty__c = 3);
        Widget__c r = [SELECT FIELDS(CUSTOM) FROM Widget__c LIMIT 200];
        Assert.areEqual(3, r.Qty__c, '3 ;; r.Qty__c');
    }
}
