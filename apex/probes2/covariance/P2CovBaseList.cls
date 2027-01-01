@IsTest
private class P2CovBaseList {
    @IsTest
    static void check() {
        List<B> l = new List<K>{new K()};
        List<K> k = (List<K>) l;
        Assert.areEqual(1, k.size(), '1 ;; k.size()');
    }

    virtual class B {}
    class K extends B {}
}
