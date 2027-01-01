@IsTest
private class ProbeSoqlOffset {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<Account> r = [SELECT Name FROM Account ORDER BY Name ASC LIMIT 1 OFFSET 1];
        Assert.areEqual('Beta', r[0].Name, 'areEqual(\'Beta\', r[0].Name)');
    }
}
