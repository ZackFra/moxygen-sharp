@IsTest
private class P2SoqlBindExpr {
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
        Assert.areEqual(1, [SELECT COUNT() FROM Contact WHERE AccountId = :b.Id], '1 ;; [SELECT COUNT() FROM Contact WHERE AccountId = :b.Id]');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Name = :('Al' + 'pha')], '1 ;; [SELECT COUNT() FROM Account WHERE Name = :(\'Al\' + \'pha\')]');
        Integer lim = 2;
        Assert.areEqual(2, [SELECT Id FROM Account LIMIT :lim].size(), '2 ;; [SELECT Id FROM Account LIMIT :lim].size()');
    }
}
