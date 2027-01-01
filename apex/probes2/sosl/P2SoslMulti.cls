@IsTest
private class P2SoslMulti {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        List<List<SObject>> r = [FIND 'Zebra' RETURNING Contact(Id), Account(Id)];
        Assert.areEqual(2, r.size(), '2 ;; r.size()');
        Assert.isTrue(r[0][0] instanceof Contact, 'r[0][0] instanceof Contact');
        Assert.isTrue(r[1][0] instanceof Account, 'r[1][0] instanceof Account');
    }
}
