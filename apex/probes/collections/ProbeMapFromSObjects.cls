@IsTest
private class ProbeMapFromSObjects {
    @IsTest
    static void check() {
        List<Account> accts = new List<Account>{new Account(Name = 'A'), new Account(Name = 'B')};
        insert accts;
        Map<Id, Account> m = new Map<Id, Account>(accts);
        Assert.areEqual('B', m.get(accts[1].Id).Name, 'areEqual(\'B\', m.get(accts[1].Id).Name)');
    }
}
