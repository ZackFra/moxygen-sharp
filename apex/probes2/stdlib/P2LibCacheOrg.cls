@IsTest
private class P2LibCacheOrg {
    @IsTest
    static void check() {
        Cache.Org.put('k1', 'v');
        Assert.areEqual('v', Cache.Org.get('k1'), '\'v\' ;; Cache.Org.get(\'k1\')');
        Assert.isTrue(Cache.Org.contains('k1'), 'Cache.Org.contains(\'k1\')');
        Assert.isTrue(Cache.Org.remove('k1'), 'Cache.Org.remove(\'k1\')');
        Assert.isFalse(Cache.Org.contains('k1'), 'Cache.Org.contains(\'k1\')');
        Assert.isNull(Cache.Org.get('k1'), 'Cache.Org.get(\'k1\')');
    }
}
