@IsTest
private class ProbeListDeepClone {
    @IsTest
    static void check() {
        List<Account> l = new List<Account>{new Account(Name = 'A')};
        List<Account> c = l.deepClone();
        c[0].Name = 'B';
        Assert.areEqual('A', l[0].Name, 'areEqual(\'A\', l[0].Name)');
    }
}
