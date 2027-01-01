@IsTest
private class P2OopSwitchIface {
    @IsTest
    static void check() {
        Object o = new K();
        String r;
        switch on o {
            when I i { r = i.f(); }
            when else { r = 'no'; }
        }
        Assert.areEqual('k', r, '\'k\' ;; r');
    }

    interface I { String f(); }
    class K implements I { public String f() { return 'k'; } }
}
