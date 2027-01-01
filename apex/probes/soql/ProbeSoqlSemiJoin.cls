@IsTest
private class ProbeSoqlSemiJoin {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Account a = [SELECT Id FROM Account WHERE Name = 'Beta'];
        insert new Contact(LastName = 'Kid', AccountId = a.Id);
        List<Account> r = [SELECT Name FROM Account WHERE Id IN (SELECT AccountId FROM Contact)];
        Assert.areEqual(1, r.size(), 'areEqual(1, r.size())');
        Assert.areEqual('Beta', r[0].Name, 'areEqual(\'Beta\', r[0].Name)');
        Assert.areEqual(2, [SELECT Id FROM Account WHERE Id NOT IN (SELECT AccountId FROM Contact)].size(), 'areEqual(2, [SELECT Id FROM Account WHERE Id NOT IN (SELECT AccountId FROM Contact)].size())');
    }
}
