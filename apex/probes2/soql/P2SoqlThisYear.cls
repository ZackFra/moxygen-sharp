@IsTest
private class P2SoqlThisYear {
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
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity WHERE CloseDate = THIS_YEAR AND Name = 'today'], '1 ;; [SELECT COUNT() FROM Opportunity WHERE CloseDate = THIS_YEAR AND Name = \'today\']');
        Assert.areEqual(0, [SELECT COUNT() FROM Opportunity WHERE CloseDate = THIS_YEAR AND Name IN ('old', 'far')], '0 ;; [SELECT COUNT() FROM Opportunity WHERE CloseDate = THIS_YEAR AND Name IN (\'old\', \'far\')]');
    }
}
