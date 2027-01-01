@IsTest
private class P2SoqlTomorrow {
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
        Assert.areEqual('tom', [SELECT Name FROM Opportunity WHERE CloseDate = TOMORROW].Name, '\'tom\' ;; [SELECT Name FROM Opportunity WHERE CloseDate = TOMORROW].Name');
    }
}
