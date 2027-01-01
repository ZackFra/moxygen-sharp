@IsTest
private class P2OopInheritedImpl {
    @IsTest
    static void check() {
        I i = new K();
        Assert.areEqual(1, i.f(), '1 ;; i.f()');
    }

    interface I { Integer f(); }
    virtual class B { public Integer f() { return 1; } }
    class K extends B implements I {}
}
