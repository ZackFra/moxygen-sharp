@IsTest
private class P2OopDispatch {
    @IsTest
    static void check() {
        B x = new K();
        Assert.areEqual('k', x.outer(), '\'k\' ;; x.outer()');
    }

    virtual class B { String outer() { return inner(); } virtual String inner() { return 'b'; } }
    class K extends B { override String inner() { return 'k'; } }
}
