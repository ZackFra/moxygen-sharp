@IsTest
private class ProbeDmlAllRows {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        delete a;
        Account r = [SELECT IsDeleted FROM Account WHERE Id = :a.Id ALL ROWS];
        Assert.isTrue(r.IsDeleted, 'isTrue(r.IsDeleted)');
    }
}
