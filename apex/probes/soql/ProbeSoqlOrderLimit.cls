@IsTest
private class ProbeSoqlOrderLimit {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<Account> r = [SELECT Name FROM Account ORDER BY NumberOfEmployees DESC LIMIT 2];
        Assert.areEqual(2, r.size(), 'areEqual(2, r.size())');
        Assert.areEqual('Gamma', r[0].Name, 'areEqual(\'Gamma\', r[0].Name)');
    }
}
