@IsTest
private class P2LibCacheObj {
    @IsTest
    static void check() {
        String failure; try { Cache.Org.put('acct', new Account(Name = 'c'), 600, Cache.Visibility.ALL, false); } catch (Cache.Org.OrgCacheException caughtEx) { failure = caughtEx.getMessage(); }
        Assert.isTrue(failure != null && failure.startsWith('A default partition was not found'), 'no default partition');
    }
}
