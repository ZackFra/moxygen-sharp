@IsTest
private class P2OopInstanceOfChain {
    @IsTest
    static void check() {
        Object o = new K();
        Assert.isTrue(o instanceof K, 'o instanceof K');
        Assert.isTrue(o instanceof B, 'o instanceof B');
        Assert.isTrue(o instanceof I, 'o instanceof I');
        Assert.isFalse(o instanceof J, 'o instanceof J');
    }

    interface I {}
    interface J {}
    virtual class B implements I {}
    class K extends B {}
}
