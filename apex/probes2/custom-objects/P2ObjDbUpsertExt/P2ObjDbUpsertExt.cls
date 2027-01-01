@IsTest
private class P2ObjDbUpsertExt {
    @IsTest
    static void check() {
        Database.UpsertResult r1 = Database.upsert(new Widget__c(Name = 'a', Code__c = 'K'), Widget__c.Code__c);
        Database.UpsertResult r2 = Database.upsert(new Widget__c(Name = 'b', Code__c = 'K'), Widget__c.Code__c);
        Assert.isTrue(r1.isCreated(), 'r1.isCreated()');
        Assert.isFalse(r2.isCreated(), 'r2.isCreated()');
        Assert.areEqual(r1.getId(), r2.getId(), 'r1.getId() ;; r2.getId()');
    }
}
