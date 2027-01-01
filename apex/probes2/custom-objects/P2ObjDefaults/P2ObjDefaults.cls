@IsTest
private class P2ObjDefaults {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'w');
        Widget__c r = [SELECT Active__c, Stage__c FROM Widget__c];
        Assert.isTrue(r.Active__c, 'r.Active__c');
        Assert.areEqual('Alpha', r.Stage__c, '\'Alpha\' ;; r.Stage__c');
    }
}
