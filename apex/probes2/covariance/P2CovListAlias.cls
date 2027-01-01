@IsTest
private class P2CovListAlias {
    @IsTest
    static void check() {
        List<Account> a = new List<Account>();
        List<SObject> s = a;
        s.add(new Account(Name = 'x'));
        Assert.areEqual(1, a.size(), '1 ;; a.size()');
    }
}
