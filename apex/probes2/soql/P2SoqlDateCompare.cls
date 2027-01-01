@IsTest
private class P2SoqlDateCompare {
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
        Assert.areEqual(2, [SELECT COUNT() FROM Opportunity WHERE CloseDate < TODAY], '2 ;; [SELECT COUNT() FROM Opportunity WHERE CloseDate < TODAY]');
        Assert.areEqual(3, [SELECT COUNT() FROM Opportunity WHERE CloseDate >= TODAY], '3 ;; [SELECT COUNT() FROM Opportunity WHERE CloseDate >= TODAY]');
    }
}
