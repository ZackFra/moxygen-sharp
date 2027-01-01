@IsTest
private class P2AsyLocator {
    @IsTest
    static void check() {
        insert new Account(Name = 'a');
        Database.QueryLocator ql = Database.getQueryLocator('SELECT Id FROM Account');
        Assert.isTrue(ql.getQuery().containsIgnoreCase('account'), 'ql.getQuery().containsIgnoreCase(\'account\')');
        Database.QueryLocatorIterator it = ql.iterator();
        Assert.isTrue(it.hasNext(), 'it.hasNext()');
        Assert.isNotNull(it.next().Id, 'it.next().Id');
        Assert.isFalse(it.hasNext(), 'it.hasNext()');
    }
}
