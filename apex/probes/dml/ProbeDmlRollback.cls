@IsTest
private class ProbeDmlRollback {
    @IsTest
    static void check() {
        Savepoint sp = Database.setSavepoint();
        insert new Account(Name = 'A');
        Database.rollback(sp);
        Assert.areEqual(0, [SELECT COUNT() FROM Account], 'areEqual(0, [SELECT COUNT() FROM Account])');
    }
}
