@IsTest
private class P2LibCacheBadKey {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Cache.Org.put('bad key!', 'v'); } catch (Cache.InvalidParamException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected Cache.InvalidParamException: Cache.Org.put(\'bad key!\', \'v\');'); }
    }
}
