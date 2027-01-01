@IsTest
private class P2SoqlBindEmpty {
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
        List<Id> ids = new List<Id>();
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE Id IN :ids], '0 ;; [SELECT COUNT() FROM Account WHERE Id IN :ids]');
        Assert.areEqual(4, [SELECT COUNT() FROM Account WHERE Id NOT IN :ids], '4 ;; [SELECT COUNT() FROM Account WHERE Id NOT IN :ids]');
    }
}
