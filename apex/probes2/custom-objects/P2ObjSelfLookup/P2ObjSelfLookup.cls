@IsTest
private class P2ObjSelfLookup {
    @IsTest
    static void check() {
        Widget__c p = new Widget__c(Name = 'p');
        insert p;
        insert new Widget__c(Name = 'c', Up__c = p.Id);
        Set<Id> parents = new Set<Id>{p.Id};
        Assert.areEqual(1, [SELECT COUNT() FROM Widget__c WHERE Up__c IN :parents], '1 ;; [SELECT COUNT() FROM Widget__c WHERE Up__c IN :parents]');
        Assert.areEqual(1, [SELECT (SELECT Id FROM Downs__r) FROM Widget__c WHERE Id = :p.Id].Downs__r.size(), '1 ;; [SELECT (SELECT Id FROM Downs__r) FROM Widget__c WHERE Id = :p.Id].Downs__r.size()');
    }
}
