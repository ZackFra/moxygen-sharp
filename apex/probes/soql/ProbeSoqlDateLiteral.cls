@IsTest
private class ProbeSoqlDateLiteral {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        insert new Opportunity(Name = 'Opp', StageName = 'Prospecting', CloseDate = Date.today());
        Assert.areEqual(1, [SELECT Id FROM Opportunity WHERE CloseDate = TODAY].size(), 'areEqual(1, [SELECT Id FROM Opportunity WHERE CloseDate = TODAY].size())');
        Assert.areEqual(0, [SELECT Id FROM Opportunity WHERE CloseDate = YESTERDAY].size(), 'areEqual(0, [SELECT Id FROM Opportunity WHERE CloseDate = YESTERDAY].size())');
    }
}
