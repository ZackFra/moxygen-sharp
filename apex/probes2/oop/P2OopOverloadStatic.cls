@IsTest
private class P2OopOverloadStatic {
    @IsTest
    static void check() {
        B b = new K();
        Assert.areEqual('b', pick(b), '\'b\' ;; pick(b)');
        Assert.areEqual('k', pick((K) b), '\'k\' ;; pick((K) b)');
    }

    virtual class B {}
    class K extends B {}
    static String pick(B x) { return 'b'; }
    static String pick(K x) { return 'k'; }
}
