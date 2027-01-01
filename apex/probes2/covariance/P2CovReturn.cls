@IsTest
private class P2CovReturn {
    @IsTest
    static void check() {
        List<Account> a = make();
        Assert.areEqual(1, a.size(), '1 ;; a.size()');
    }

    static List<SObject> make() { return new List<Account>{new Account()}; }
}
