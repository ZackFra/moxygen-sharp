@IsTest
private class ProbeDmlDeleteResult {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        Assert.isTrue(Database.delete(a.Id).isSuccess(), 'isTrue(Database.delete(a.Id).isSuccess())');
    }
}
