@IsTest
private class P2SoslOffset {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        List<List<SObject>> r = [FIND 'Zebra' RETURNING Account(Name ORDER BY Name LIMIT 1 OFFSET 1)];
        Assert.areEqual('Zebra2', ((Account) r[0][0]).Name, '\'Zebra2\' ;; ((Account) r[0][0]).Name');
    }
}
