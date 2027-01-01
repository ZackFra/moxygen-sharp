@IsTest
private class P2SoslLimits {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        Search.query('FIND {Zebra} RETURNING Account(Id)');
        Assert.areEqual(1, Limits.getSoslQueries(), '1 ;; Limits.getSoslQueries()');
        Assert.areEqual(20, Limits.getLimitSoslQueries(), '20 ;; Limits.getLimitSoslQueries()');
    }
}
