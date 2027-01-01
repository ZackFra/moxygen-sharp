@IsTest
private class P2ObjTooLong {
    @IsTest
    static void check() {
        Database.SaveResult r = Database.insert(new Widget__c(Name = 'a', Code__c = 'x'.repeat(30)), false);
        Assert.isFalse(r.isSuccess(), 'r.isSuccess()');
        Assert.areEqual(StatusCode.STRING_TOO_LONG, r.getErrors()[0].getStatusCode(), 'StatusCode.STRING_TOO_LONG ;; r.getErrors()[0].getStatusCode()');
    }
}
