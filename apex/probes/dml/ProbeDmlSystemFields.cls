@IsTest
private class ProbeDmlSystemFields {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        Account r = [SELECT CreatedDate, OwnerId FROM Account WHERE Id = :a.Id];
        Assert.isNotNull(r.CreatedDate, 'isNotNull(r.CreatedDate)');
        Assert.areEqual(UserInfo.getUserId(), r.OwnerId, 'areEqual(UserInfo.getUserId(), r.OwnerId)');
    }
}
