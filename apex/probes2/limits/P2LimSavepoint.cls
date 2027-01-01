@IsTest
private class P2LimSavepoint {
    @IsTest
    static void check() {
        Savepoint sp = Database.setSavepoint();
        Database.rollback(sp);
        Assert.areEqual(2, Limits.getDmlStatements(), '2 ;; Limits.getDmlStatements()');
    }
}
