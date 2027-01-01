@IsTest
private class ProbeSoqlDynamicBind {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        String n = 'Alpha';
        Assert.areEqual(1, Database.query('SELECT Id FROM Account WHERE Name = :n').size(), 'areEqual(1, Database.query(\'SELECT Id FROM Account WHERE Name = :n\').size())');
    }
}
