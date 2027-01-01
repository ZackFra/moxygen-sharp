@IsTest
private class P2SoslDynamic {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        List<List<SObject>> r = Search.query('FIND {Zebra} IN ALL FIELDS RETURNING Account(Id)');
        Assert.areEqual(2, r[0].size(), '2 ;; r[0].size()');
    }
}
