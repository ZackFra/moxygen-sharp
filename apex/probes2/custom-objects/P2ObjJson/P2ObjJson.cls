@IsTest
private class P2ObjJson {
    @IsTest
    static void check() {
        Widget__c w = (Widget__c) JSON.deserialize('{"Name":"j","Qty__c":3}', Widget__c.class);
        Assert.areEqual(3, w.Qty__c, '3 ;; w.Qty__c');
    }
}
