@IsTest
private class P2TstSavepoint {
    @IsTest
    static void check() {
        Savepoint sp = Database.setSavepoint();
        insert new Account(Name = 'x');
        Database.rollback(sp);
        Assert.areEqual(0, [SELECT COUNT() FROM Account], '0 ;; [SELECT COUNT() FROM Account]');
        Database.releaseSavepoint(Database.setSavepoint());
    }
}
