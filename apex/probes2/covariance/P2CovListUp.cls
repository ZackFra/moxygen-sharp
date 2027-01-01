@IsTest
private class P2CovListUp {
    @IsTest
    static void check() {
        List<Account> a = new List<Account>{new Account(Name = 'x')};
        List<SObject> s = a;
        Assert.areEqual('x', s[0].get('Name'), '\'x\' ;; s[0].get(\'Name\')');
    }
}
