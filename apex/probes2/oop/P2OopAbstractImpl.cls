@IsTest
private class P2OopAbstractImpl {
    @IsTest
    static void check() {
        I i = new K();
        Assert.areEqual(1, i.f(), '1 ;; i.f()');
    }

    interface I { Integer f(); }
    abstract class B implements I { public abstract Integer f(); }
    class K extends B { public override Integer f() { return 1; } }
}
