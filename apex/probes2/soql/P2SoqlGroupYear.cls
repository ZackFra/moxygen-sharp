@IsTest
private class P2SoqlGroupYear {
    @IsTest
    static void check() {
        insert new List<Opportunity>{
            new Opportunity(Name = 'o1', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 1, 15), Amount = 10),
            new Opportunity(Name = 'o2', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 2, 20), Amount = 20),
            new Opportunity(Name = 'o3', StageName = 'Prospecting', CloseDate = Date.newInstance(2021, 5, 10), Amount = 30)
        };
        List<AggregateResult> r = [SELECT CALENDAR_YEAR(CloseDate) y, COUNT(Id) n FROM Opportunity GROUP BY CALENDAR_YEAR(CloseDate) ORDER BY CALENDAR_YEAR(CloseDate)];
        Assert.areEqual(2020, r[0].get('y'), '2020 ;; r[0].get(\'y\')');
        Assert.areEqual(2, r[0].get('n'), '2 ;; r[0].get(\'n\')');
    }
}
