@IsTest
private class ProbeLibLimits {
    @IsTest
    static void check() {
        Integer before = Limits.getQueries();
        List<Account> l = [SELECT Id FROM Account];
        Assert.areEqual(before + 1, Limits.getQueries(), 'areEqual(before + 1, Limits.getQueries())');
        Assert.areEqual(100, Limits.getLimitQueries(), 'areEqual(100, Limits.getLimitQueries())');
        insert new Account(Name = 'A');
        Assert.areEqual(1, Limits.getDmlStatements(), 'areEqual(1, Limits.getDmlStatements())');
        Assert.areEqual(150, Limits.getLimitDmlStatements(), 'areEqual(150, Limits.getLimitDmlStatements())');
    }
}
