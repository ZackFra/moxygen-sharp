@IsTest
private class P2SoslBasic {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        List<List<SObject>> r = [FIND 'Zebra' IN ALL FIELDS RETURNING Account(Id, Name)];
        Assert.areEqual(1, r.size(), '1 ;; r.size()');
        Assert.areEqual(2, r[0].size(), '2 ;; r[0].size()');
    }
}
