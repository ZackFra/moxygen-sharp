@IsTest
private class ProbeSoqlBind {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        String n = 'Gamma';
        Account a = [SELECT Name FROM Account WHERE Name = :n];
        Assert.areEqual('Gamma', a.Name, 'areEqual(\'Gamma\', a.Name)');
    }
}
