@IsTest
private class ProbeDmlUpsertResult {
    @IsTest
    static void check() {
        Database.UpsertResult r = Database.upsert(new Account(Name = 'A'));
        Assert.isTrue(r.isSuccess());
        Assert.isTrue(r.isCreated());
    }
}
