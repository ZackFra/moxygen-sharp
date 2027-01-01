@IsTest
private class P2LibCacheSession {
    @IsTest
    static void check() {
        Cache.Session.put('k1', 5, 300);
        Assert.areEqual(5, Cache.Session.get('k1'), '5 ;; Cache.Session.get(\'k1\')');
        Assert.isTrue(Cache.Session.getKeys().contains('k1'), 'Cache.Session.getKeys().contains(\'k1\')');
    }
}
