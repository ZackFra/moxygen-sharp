@IsTest
private class P2LimQueries {
    @IsTest
    static void check() {
        Integer n = [SELECT COUNT() FROM Account];
        List<Account> l = Database.query('SELECT Id FROM Account');
        Assert.areEqual(2, Limits.getQueries(), '2 ;; Limits.getQueries()');
    }
}
