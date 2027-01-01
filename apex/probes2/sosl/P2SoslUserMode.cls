@IsTest
private class P2SoslUserMode {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        Assert.areEqual(2, Search.query('FIND {Zebra} RETURNING Account(Id)', AccessLevel.USER_MODE)[0].size(), '2 ;; Search.query(\'FIND {Zebra} RETURNING Account(Id)\', AccessLevel.USER_MODE)[0].size()');
    }
}
