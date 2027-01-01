@IsTest
private class P2LibCacheBuilder {
    @IsTest
    static void check() {
        String failure; try { Cache.Org.get(CB.class, 'k'); } catch (Cache.Org.OrgCacheException caughtEx) { failure = caughtEx.getMessage(); }
        Assert.isTrue(failure != null && failure.startsWith('A default partition was not found'), 'no default partition');
    }
}
