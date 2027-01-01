@IsTest
private class P2OopPropOverride {
    @IsTest
    static void check() {
        B b = new K();
        Assert.areEqual(2, b.v, '2 ;; b.v');
    }

    virtual class B { Integer v { get { return read(); } } virtual Integer read() { return 1; } }
    class K extends B { override Integer read() { return 2; } }
}
