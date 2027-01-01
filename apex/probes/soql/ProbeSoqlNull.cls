@IsTest
private class ProbeSoqlNull {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Assert.areEqual(3, [SELECT Id FROM Account WHERE Phone = null].size(), 'areEqual(3, [SELECT Id FROM Account WHERE Phone = null].size())');
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Phone != null].size(), 'areEqual(0, [SELECT Id FROM Account WHERE Phone != null].size())');
    }
}
