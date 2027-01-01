@IsTest
private class P2SoqlSemiJoinTwo {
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
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Id IN (SELECT AccountId FROM Contact WHERE Title = 'X') AND Id NOT IN (SELECT AccountId FROM Contact WHERE Title = 'Y')], '1 ;; [SELECT COUNT() FROM Account WHERE Id IN (SELECT AccountId FROM Contact WHERE Title = \'X\') AND Id NOT IN (SELECT AccountId FROM Contact WHERE Title = \'Y\')]');
    }
}
