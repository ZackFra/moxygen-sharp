@IsTest
private class P2SoslCast {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        List<Account> r = [FIND 'Zebra' RETURNING Account(Id)][0];
        Assert.areEqual(2, r.size(), '2 ;; r.size()');
    }
}
