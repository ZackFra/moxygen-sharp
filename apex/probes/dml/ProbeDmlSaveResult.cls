@IsTest
private class ProbeDmlSaveResult {
    @IsTest
    static void check() {
        Database.SaveResult sr = Database.insert(new Account(Name = 'A'));
        Assert.isTrue(sr.isSuccess());
        Assert.isNotNull(sr.getId());
    }
}
