@IsTest
private class ProbeDmlDelete {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        delete a;
        Assert.areEqual(0, [SELECT COUNT() FROM Account], 'areEqual(0, [SELECT COUNT() FROM Account])');
    }
}
