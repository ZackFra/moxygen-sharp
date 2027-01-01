@IsTest
private class ProbeSoqlAndOr {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Assert.areEqual(1, [SELECT Id FROM Account WHERE Industry = 'Energy' AND NumberOfEmployees > 15].size(), 'areEqual(1, [SELECT Id FROM Account WHERE Industry = \'Energy\' AND NumberOfEmployees > 15].size())');
        Assert.areEqual(2, [SELECT Id FROM Account WHERE Name = 'Alpha' OR Name = 'Gamma'].size(), 'areEqual(2, [SELECT Id FROM Account WHERE Name = \'Alpha\' OR Name = \'Gamma\'].size())');
        Assert.areEqual(2, [SELECT Id FROM Account WHERE (Name = 'Alpha' OR Name = 'Gamma') AND NumberOfEmployees >= 10].size(), 'areEqual(2, [SELECT Id FROM Account WHERE (Name = \'Alpha\' OR Name = \'Gamma\') AND NumberOfEmployees >= 10].size())');
    }
}
