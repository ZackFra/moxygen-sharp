@IsTest
private class ProbeSoqlInLiteral {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Assert.areEqual(2, [SELECT Id FROM Account WHERE Name IN ('Alpha', 'Beta')].size(), 'areEqual(2, [SELECT Id FROM Account WHERE Name IN (\'Alpha\', \'Beta\')].size())');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name NOT IN ('Alpha', 'Beta')].size(), 'areEqual(1, [SELECT Id FROM Account WHERE Name NOT IN (\'Alpha\', \'Beta\')].size())');
    }
}
