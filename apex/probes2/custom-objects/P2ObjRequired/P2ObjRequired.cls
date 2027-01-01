@IsTest
private class P2ObjRequired {
    @IsTest
    static void check() {
        Database.SaveResult r = Database.insert(new Tick__c(), false);
        Assert.isFalse(r.isSuccess(), 'r.isSuccess()');
        Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, r.getErrors()[0].getStatusCode(), 'StatusCode.REQUIRED_FIELD_MISSING ;; r.getErrors()[0].getStatusCode()');
    }
}
