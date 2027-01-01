@IsTest
private class P2SoslWhere {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        List<List<SObject>> r = [FIND 'Zebra' IN NAME FIELDS RETURNING Account(Name WHERE Industry = 'Energy')];
        Assert.areEqual(1, r[0].size(), '1 ;; r[0].size()');
        Assert.areEqual('Zebra', ((Account) r[0][0]).Name, '\'Zebra\' ;; ((Account) r[0][0]).Name');
    }
}
