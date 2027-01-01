@IsTest
private class ProbeDmlInsert {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        Assert.isNull(a.Id, 'isNull(a.Id)');
        insert a;
        Assert.isNotNull(a.Id, 'isNotNull(a.Id)');
    }
}
