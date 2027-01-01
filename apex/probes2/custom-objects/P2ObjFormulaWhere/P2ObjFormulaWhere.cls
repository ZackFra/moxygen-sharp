@IsTest
private class P2ObjFormulaWhere {
    @IsTest
    static void check() {
        insert new List<Widget__c>{new Widget__c(Name = 'a', Qty__c = 1), new Widget__c(Name = 'b', Qty__c = 20)};
        Assert.areEqual('b', [SELECT Name FROM Widget__c WHERE Total__c > 10].Name, '\'b\' ;; [SELECT Name FROM Widget__c WHERE Total__c > 10].Name');
        Assert.isTrue(Widget__c.Total__c.getDescribe().isCalculated(), 'Widget__c.Total__c.getDescribe().isCalculated()');
    }
}
