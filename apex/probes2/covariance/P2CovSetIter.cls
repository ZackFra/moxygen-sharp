@IsTest
private class P2CovSetIter {
    @IsTest
    static void check() {
        Iterable<String> it = new Set<String>{'a'};
        Assert.areEqual('a', it.iterator().next(), '\'a\' ;; it.iterator().next()');
    }
}
