@IsTest
private class ProbeDmlUpsert {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        upsert a;
        Assert.isNotNull(a.Id, 'isNotNull(a.Id)');
        a.Name = 'B';
        upsert a;
        Assert.areEqual(1, [SELECT COUNT() FROM Account], 'areEqual(1, [SELECT COUNT() FROM Account])');
    }
}
