@IsTest
private class P2OopExHierarchy {
    @IsTest
    static void check() {
        String r;
        try { throw new KException('m'); } catch (BException e) { r = e.getMessage(); }
        Assert.areEqual('m', r, '\'m\' ;; r');
    }

    virtual class BException extends Exception {}
    class KException extends BException {}
}
