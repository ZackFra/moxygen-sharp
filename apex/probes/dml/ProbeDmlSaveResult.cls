@IsTest
private class ProbeDmlSaveResult {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        Database.SaveResult sr = Database.insert(a);
        Assert.isTrue(sr.isSuccess(), 'isTrue(sr.isSuccess())');
        Assert.isNotNull(sr.getId(), 'isNotNull(sr.getId())');
    }
}
