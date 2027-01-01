@IsTest
private class P2SoqlLastNextYear {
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
        Assert.areEqual(0, [SELECT COUNT() FROM Opportunity WHERE CloseDate = LAST_YEAR AND Name = 'today'], '0 ;; [SELECT COUNT() FROM Opportunity WHERE CloseDate = LAST_YEAR AND Name = \'today\']');
        Assert.areEqual(0, [SELECT COUNT() FROM Opportunity WHERE CloseDate = NEXT_YEAR AND Name = 'today'], '0 ;; [SELECT COUNT() FROM Opportunity WHERE CloseDate = NEXT_YEAR AND Name = \'today\']');
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity WHERE CloseDate = LAST_N_YEARS:5 AND Name = 'old'], '1 ;; [SELECT COUNT() FROM Opportunity WHERE CloseDate = LAST_N_YEARS:5 AND Name = \'old\']');
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity WHERE CloseDate = NEXT_N_YEARS:5 AND Name = 'far'], '1 ;; [SELECT COUNT() FROM Opportunity WHERE CloseDate = NEXT_N_YEARS:5 AND Name = \'far\']');
    }
}
