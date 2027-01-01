@IsTest
private class P2SoslBind {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Zebra', Industry = 'Energy');
        Account b = new Account(Name = 'Zebra2', Industry = 'Banking');
        insert new List<Account>{a, b};
        Contact c = new Contact(LastName = 'Zebra', AccountId = a.Id);
        insert c;
        Test.setFixedSearchResults(new List<Id>{a.Id, b.Id, c.Id});
        String term = 'Zebra';
        String ind = 'Banking';
        List<List<SObject>> r = [FIND :term RETURNING Account(Id WHERE Industry = :ind)];
        Assert.areEqual(b.Id, r[0][0].Id, 'b.Id ;; r[0][0].Id');
    }
}
