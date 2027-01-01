@IsTest
private class ProbeSoqlWhere {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<Account> r = [SELECT Id, Name FROM Account WHERE Name = 'Beta'];
        Assert.areEqual(1, r.size(), 'areEqual(1, r.size())');
        Assert.areEqual('Beta', r[0].Name, 'areEqual(\'Beta\', r[0].Name)');
    }
}
