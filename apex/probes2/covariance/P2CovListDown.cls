@IsTest
private class P2CovListDown {
    @IsTest
    static void check() {
        List<SObject> s = new List<Account>{new Account(Name = 'x')};
        List<Account> a = (List<Account>) s;
        Assert.areEqual('x', a[0].Name, '\'x\' ;; a[0].Name');
    }
}
