@IsTest
private class P2OopProtected {
    @IsTest
    static void check() {
        Assert.areEqual(5, new K().get(), '5 ;; new K().get()');
    }

    virtual class B { protected Integer v = 5; }
    class K extends B { Integer get() { return v; } }
}
