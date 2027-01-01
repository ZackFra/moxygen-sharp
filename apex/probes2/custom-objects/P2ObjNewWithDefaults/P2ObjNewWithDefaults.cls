@IsTest
private class P2ObjNewWithDefaults {
    @IsTest
    static void check() {
        Widget__c w = (Widget__c) Widget__c.SObjectType.newSObject(null, true);
        Assert.isTrue(w.Active__c, 'w.Active__c');
    }
}
