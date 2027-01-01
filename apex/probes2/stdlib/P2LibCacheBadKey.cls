@IsTest
private class P2LibCacheBadKey {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Cache.Org.put('bad key!', 'v'); } catch (Cache.InvalidParamException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected Cache.InvalidParamException: Cache.Org.put(\'bad key!\', \'v\');'); }
    }
}
