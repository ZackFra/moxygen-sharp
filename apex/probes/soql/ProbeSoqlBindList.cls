@IsTest
private class ProbeSoqlBindList {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Set<String> names = new Set<String>{'Alpha', 'Gamma'};
        Assert.areEqual(2, [SELECT Id FROM Account WHERE Name IN :names].size(), 'areEqual(2, [SELECT Id FROM Account WHERE Name IN :names].size())');
    }
}
