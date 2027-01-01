@IsTest
private class P2SoqlChildMulti {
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
        insert new Opportunity(Name = 'o', StageName = 'Prospecting', CloseDate = Date.today(), AccountId = a.Id);
        Account r = [SELECT Id, (SELECT Id FROM Contacts), (SELECT Name FROM Opportunities) FROM Account WHERE Id = :a.Id];
        Assert.areEqual(2, r.Contacts.size(), '2 ;; r.Contacts.size()');
        Assert.areEqual('o', r.Opportunities[0].Name, '\'o\' ;; r.Opportunities[0].Name');
    }
}
