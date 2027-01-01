@IsTest
private class P2OopExHierarchy {
    @IsTest
    static void check() {
        String r;
        try { throw new K('m'); } catch (B e) { r = e.getMessage(); }
        Assert.areEqual('m', r, '\'m\' ;; r');
    }

    virtual class B extends Exception {}
    class K extends B {}
}
