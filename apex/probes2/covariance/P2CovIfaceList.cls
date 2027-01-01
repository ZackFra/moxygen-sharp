@IsTest
private class P2CovIfaceList {
    @IsTest
    static void check() {
        List<I> l = new List<K>{new K()};
        Assert.areEqual(1, l[0].f(), '1 ;; l[0].f()');
    }

    interface I { Integer f(); }
    class K implements I { public Integer f() { return 1; } }
}
