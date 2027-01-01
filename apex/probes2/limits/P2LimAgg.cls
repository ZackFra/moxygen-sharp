@IsTest
private class P2LimAgg {
    @IsTest
    static void check() {
        List<Account> l = [SELECT Id, (SELECT Id FROM Contacts) FROM Account];
        Assert.areEqual(1, Limits.getAggregateQueries(), '1 ;; Limits.getAggregateQueries()');
    }
}
