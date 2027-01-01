@IsTest
private class P2OopThreeLevel {
    @IsTest
    static void check() {
        A x = new C();
        Assert.areEqual('abc', x.f(), '\'abc\' ;; x.f()');
    }

    virtual class A { virtual String f() { return 'a'; } }
    virtual class B extends A { virtual override String f() { return super.f() + 'b'; } }
    class C extends B { override String f() { return super.f() + 'c'; } }
}
