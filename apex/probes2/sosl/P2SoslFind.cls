@IsTest
private class P2SoslFind {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        Search.SearchResults r = Search.find('FIND {Zebra} IN ALL FIELDS RETURNING Account(Id)');
        Assert.areEqual(2, r.get('Account').size(), '2 ;; r.get(\'Account\').size()');
        Assert.isNotNull(r.get('Account')[0].getSObject().Id, 'r.get(\'Account\')[0].getSObject().Id');
    }
}
