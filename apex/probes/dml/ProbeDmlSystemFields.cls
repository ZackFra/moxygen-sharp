@IsTest
private class ProbeDmlSystemFields {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        Account r = [SELECT CreatedDate, CreatedById, OwnerId FROM Account WHERE Id = :a.Id];
        Assert.isNotNull(r.CreatedDate);
        Assert.areEqual(UserInfo.getUserId(), r.CreatedById);
        Assert.areEqual(UserInfo.getUserId(), r.OwnerId);
    }
}
