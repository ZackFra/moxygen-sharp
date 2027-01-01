@IsTest
private class ProbeSoqlNullsLast {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        insert new Account(Name = 'Delta');
        List<Account> r = [SELECT Name FROM Account ORDER BY NumberOfEmployees ASC NULLS LAST];
        Assert.areEqual('Delta', r[3].Name, 'areEqual(\'Delta\', r[3].Name)');
    }
}
