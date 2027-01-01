@IsTest
private class P2OopSwitchIface {
    @IsTest
    static void check() {
        SObject o = new Account(Name = 'k');
        String r;
        switch on o {
            when Account a { r = a.Name; }
            when else { r = 'no'; }
        }
        Assert.areEqual('k', r, '\'k\' ;; r');
    }
}
