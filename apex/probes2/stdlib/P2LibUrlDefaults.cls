@IsTest
private class P2LibUrlDefaults {
    @IsTest
    static void check() {
        Url u = new Url('https://example.com/a');
        Assert.areEqual(-1, u.getPort(), '-1 ;; u.getPort()');
        Assert.areEqual(443, u.getDefaultPort(), '443 ;; u.getDefaultPort()');
        Assert.isNull(u.getQuery(), 'u.getQuery()');
        Assert.isNull(u.getRef(), 'u.getRef()');
    }
}
