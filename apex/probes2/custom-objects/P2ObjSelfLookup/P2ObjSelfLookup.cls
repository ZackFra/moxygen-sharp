@IsTest
private class P2ObjSelfLookup {
    @IsTest
    static void check() {
        Widget__c p = new Widget__c(Name = 'p');
        insert p;
        insert new Widget__c(Name = 'c', Up__c = p.Id);
        Assert.areEqual(1, [SELECT COUNT() FROM Widget__c WHERE Id IN (SELECT Up__c FROM Widget__c)], '1 ;; [SELECT COUNT() FROM Widget__c WHERE Id IN (SELECT Up__c FROM Widget__c)]');
        Assert.areEqual(1, [SELECT (SELECT Id FROM Downs__r) FROM Widget__c WHERE Id = :p.Id].Downs__r.size(), '1 ;; [SELECT (SELECT Id FROM Downs__r) FROM Widget__c WHERE Id = :p.Id].Downs__r.size()');
    }
}
