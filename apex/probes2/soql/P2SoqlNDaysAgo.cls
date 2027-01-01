@IsTest
private class P2SoqlNDaysAgo {
    @IsTest
    static void check() {
        Date t = Date.today();
        insert new List<Opportunity>{
            new Opportunity(Name = 'today', StageName = 'Prospecting', CloseDate = t),
            new Opportunity(Name = 'yest', StageName = 'Prospecting', CloseDate = t.addDays(-1)),
            new Opportunity(Name = 'tom', StageName = 'Prospecting', CloseDate = t.addDays(1)),
            new Opportunity(Name = 'old', StageName = 'Prospecting', CloseDate = t.addDays(-800)),
            new Opportunity(Name = 'far', StageName = 'Prospecting', CloseDate = t.addDays(800))
        };
        Assert.areEqual('yest', [SELECT Name FROM Opportunity WHERE CloseDate = N_DAYS_AGO:1].Name, '\'yest\' ;; [SELECT Name FROM Opportunity WHERE CloseDate = N_DAYS_AGO:1].Name');
    }
}
