@IsTest
private class ProbeDmlUndelete {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        delete a;
        undelete a;
        Assert.areEqual(1, [SELECT COUNT() FROM Account], 'areEqual(1, [SELECT COUNT() FROM Account])');
    }
}
