@IsTest
private class P2ObjExtRelInsert {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'p', Code__c = 'P');
        Widget__c ch = new Widget__c(Name = 'c');
        ch.Up__r = new Widget__c(Code__c = 'P');
        insert ch;
        Assert.areEqual('p', [SELECT Up__r.Name FROM Widget__c WHERE Name = 'c'].Up__r.Name, '\'p\' ;; [SELECT Up__r.Name FROM Widget__c WHERE Name = \'c\'].Up__r.Name');
    }
}
