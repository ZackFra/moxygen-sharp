@IsTest
private class P2ObjUpsertExt {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'a', Code__c = 'K');
        upsert new Widget__c(Name = 'b', Code__c = 'K') Code__c;
        Assert.areEqual('b', [SELECT Name FROM Widget__c].Name, '\'b\' ;; [SELECT Name FROM Widget__c].Name');
    }
}
