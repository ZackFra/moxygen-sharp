@IsTest
private class P2OopIfaceOverload {
    @IsTest
    static void check() {
        I i = new K();
        Assert.areEqual('i', i.f(1), '\'i\' ;; i.f(1)');
        Assert.areEqual('s', i.f('x'), '\'s\' ;; i.f(\'x\')');
    }

    interface I { String f(Integer x); String f(String x); }
    class K implements I { public String f(Integer x) { return 'i'; } public String f(String x) { return 's'; } }
}
