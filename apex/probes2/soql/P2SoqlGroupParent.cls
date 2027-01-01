@IsTest
private class P2SoqlGroupParent {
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
        List<AggregateResult> r = [SELECT Account.Industry ind, COUNT(Id) n FROM Contact WHERE AccountId != null GROUP BY Account.Industry];
        Assert.areEqual('Energy', r[0].get('ind'), '\'Energy\' ;; r[0].get(\'ind\')');
        Assert.areEqual(3, r[0].get('n'), '3 ;; r[0].get(\'n\')');
    }
}
