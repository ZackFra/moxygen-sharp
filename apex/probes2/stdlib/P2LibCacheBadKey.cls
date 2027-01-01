@IsTest
private class P2LibCacheBadKey {
    @IsTest
    static void check() {
        String failure; try { Cache.Org.put('bad key!', 'v'); } catch (Cache.Org.OrgCacheException caughtEx) { failure = caughtEx.getMessage(); }
        Assert.isTrue(failure != null && failure.startsWith('A default partition was not found'), 'no default partition');
    }
}
