@IsTest
private class P2LibCacheSession {
    @IsTest
    static void check() {
        String failure1; try { Cache.Session.put('k1', 5, 300); } catch (Cache.Session.SessionCacheException caughtEx) { failure1 = caughtEx.getMessage(); }
        Assert.isTrue(failure1 != null && failure1.startsWith('A default partition was not found'), 'no default partition');
        String failure2; try { Cache.Session.getKeys(); } catch (Cache.Session.SessionCacheException caughtEx) { failure2 = caughtEx.getMessage(); }
        Assert.isTrue(failure2 != null && failure2.startsWith('A default partition was not found'), 'no default partition');
    }
}
