@IsTest
private class P2LimLocatorRows {
    @IsTest
    static void check() {
        Assert.areEqual(10000, Limits.getLimitQueryLocatorRows(), '10000 ;; Limits.getLimitQueryLocatorRows()');
        Database.getQueryLocator('SELECT Id FROM Account');
        Assert.areEqual(1, Limits.getQueries(), '1 ;; Limits.getQueries()');
    }
}
