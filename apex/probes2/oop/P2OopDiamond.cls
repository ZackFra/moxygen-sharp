@IsTest
private class P2OopDiamond {
    @IsTest
    static void check() {
        D d = new Impl();
        Assert.areEqual('a', ((L) d).a(), '\'a\' ;; ((L) d).a()');
        Assert.areEqual('a', ((R) d).a(), '\'a\' ;; ((R) d).a()');
    }

    interface Root { String a(); }
    interface L extends Root {}
    interface R extends Root {}
    interface D extends L {}
    class Impl implements D, R { public String a() { return 'a'; } }
}
