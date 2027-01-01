@IsTest
private class P2ObjUnique {
    @IsTest
    static void check() {
        insert new Widget__c(Name = 'a', Code__c = 'K');
        Database.SaveResult r = Database.insert(new Widget__c(Name = 'b', Code__c = 'K'), false);
        Assert.isFalse(r.isSuccess(), 'r.isSuccess()');
        Assert.areEqual(StatusCode.DUPLICATE_VALUE, r.getErrors()[0].getStatusCode(), 'StatusCode.DUPLICATE_VALUE ;; r.getErrors()[0].getStatusCode()');
    }
}
