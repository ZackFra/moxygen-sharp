@IsTest
private class ProbeSoqlCalendarYear {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        insert new Opportunity(Name = 'Opp', StageName = 'Prospecting', CloseDate = Date.newInstance(2030, 5, 5));
        Assert.areEqual(1, [SELECT Id FROM Opportunity WHERE CALENDAR_YEAR(CloseDate) = 2030].size(), 'areEqual(1, [SELECT Id FROM Opportunity WHERE CALENDAR_YEAR(CloseDate) = 2030].size())');
    }
}
