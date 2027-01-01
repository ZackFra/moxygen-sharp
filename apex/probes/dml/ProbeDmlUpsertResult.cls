@IsTest
private class ProbeDmlUpsertResult {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        Database.UpsertResult r = Database.upsert(a);
        Assert.isTrue(r.isSuccess(), 'isTrue(r.isSuccess())');
        Assert.isTrue(r.isCreated(), 'isTrue(r.isCreated())');
    }
}
