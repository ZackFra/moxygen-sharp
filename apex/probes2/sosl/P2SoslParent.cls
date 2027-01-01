@IsTest
private class P2SoslParent {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        List<List<SObject>> r = [FIND 'Zebra' RETURNING Contact(Account.Name)];
        Assert.areEqual('Zebra', ((Contact) r[0][0]).Account.Name, '\'Zebra\' ;; ((Contact) r[0][0]).Account.Name');
    }
}
