@IsTest
private class ProbeDmlCreatedBy {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        Account r = [SELECT CreatedById FROM Account WHERE Id = :a.Id];
        Assert.areEqual(UserInfo.getUserId(), r.CreatedById, 'areEqual(UserInfo.getUserId(), r.CreatedById)');
    }
}
