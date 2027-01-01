@IsTest
private class P2LibCacheOrg {
    @IsTest
    static void check() {
        String failure1; try { Cache.Org.put('k1', 'v'); } catch (Cache.Org.OrgCacheException caughtEx) { failure1 = caughtEx.getMessage(); }
        Assert.isTrue(failure1 != null && failure1.startsWith('A default partition was not found'), 'no default partition');
        String failure2; try { Cache.Org.get('k1'); } catch (Cache.Org.OrgCacheException caughtEx) { failure2 = caughtEx.getMessage(); }
        Assert.isTrue(failure2 != null && failure2.startsWith('A default partition was not found'), 'no default partition');
        String failure3; try { Cache.Org.contains('k1'); } catch (Cache.Org.OrgCacheException caughtEx) { failure3 = caughtEx.getMessage(); }
        Assert.isTrue(failure3 != null && failure3.startsWith('A default partition was not found'), 'no default partition');
        String failure4; try { Cache.Org.remove('k1'); } catch (Cache.Org.OrgCacheException caughtEx) { failure4 = caughtEx.getMessage(); }
        Assert.isTrue(failure4 != null && failure4.startsWith('A default partition was not found'), 'no default partition');
    }
}
