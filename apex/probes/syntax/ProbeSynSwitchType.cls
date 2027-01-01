@IsTest
private class ProbeSynSwitchType {
    @IsTest
    static void check() {
        SObject o = new Account(Name = 'Acme');
        String r;
        switch on o {
            when Contact c { r = 'contact'; }
            when Account a { r = a.Name; }
        }
        Assert.areEqual('Acme', r, 'areEqual(\'Acme\', r)');
    }
}
