@IsTest
private class P2SoqlExprAlias {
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
        AggregateResult r = [SELECT SUM(NumberOfEmployees), MAX(NumberOfEmployees) FROM Account];
        Assert.areEqual(60, ((Decimal) r.get('expr0')).intValue(), '60 ;; ((Decimal) r.get(\'expr0\')).intValue()');
        Assert.areEqual(30, Integer.valueOf(r.get('expr1')), '30 ;; Integer.valueOf(r.get(\'expr1\'))');
    }
}
