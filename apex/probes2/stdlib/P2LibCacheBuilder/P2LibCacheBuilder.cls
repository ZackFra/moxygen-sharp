@IsTest
private class P2LibCacheBuilder {
    @IsTest
    static void check() {
        Assert.areEqual('built-k', Cache.Org.get(CB.class, 'k'), '\'built-k\' ;; Cache.Org.get(CB.class, \'k\')');
    }
}
