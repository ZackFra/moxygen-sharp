@IsTest
private class P2RefCallInherited {
    @IsTest
    static void check() {
        Callable c = new K();
        Assert.areEqual('base', c.call('a', null), '\'base\' ;; c.call(\'a\', null)');
    }

    virtual class B implements Callable { public virtual Object call(String a, Map<String, Object> m) { return 'base'; } }
    class K extends B {}
}
