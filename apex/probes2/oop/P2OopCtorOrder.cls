@IsTest
private class P2OopCtorOrder {
    @IsTest
    static void check() {
        new K();
        Assert.areEqual('b,k', String.join(log, ','), '\'b,k\' ;; String.join(log, \',\')');
    }

    static List<String> log = new List<String>();
    virtual class B { B() { log.add('b'); } }
    class K extends B { K() { log.add('k'); } }
}
