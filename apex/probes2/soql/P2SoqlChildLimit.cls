@IsTest
private class P2SoqlChildLimit {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10, AnnualRevenue = 100);
        Account b = new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20, AnnualRevenue = 200);
        Account c = new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30, AnnualRevenue = 300);
        Account d = new Account(Name = 'Delta', Industry = 'Retail');
        insert new List<Account>{a, b, c, d};
        insert new List<Contact>{
            new Contact(LastName = 'Ann', AccountId = a.Id, Title = 'X'),
            new Contact(LastName = 'Bob', AccountId = a.Id, Title = 'Y'),
            new Contact(LastName = 'Cid', AccountId = b.Id, Title = 'X'),
            new Contact(LastName = 'Dan', Title = 'Z')
        };
        Account r = [SELECT Id, (SELECT LastName FROM Contacts ORDER BY LastName LIMIT 1) FROM Account WHERE Id = :a.Id];
        Assert.areEqual(1, r.Contacts.size(), '1 ;; r.Contacts.size()');
        Assert.areEqual('Ann', r.Contacts[0].LastName, '\'Ann\' ;; r.Contacts[0].LastName');
    }
}
