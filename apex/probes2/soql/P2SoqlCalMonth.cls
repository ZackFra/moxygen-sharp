@IsTest
private class P2SoqlCalMonth {
    @IsTest
    static void check() {
        insert new List<Opportunity>{
            new Opportunity(Name = 'o1', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 1, 15), Amount = 10),
            new Opportunity(Name = 'o2', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 2, 20), Amount = 20),
            new Opportunity(Name = 'o3', StageName = 'Prospecting', CloseDate = Date.newInstance(2021, 5, 10), Amount = 30)
        };
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity WHERE CALENDAR_MONTH(CloseDate) = 2], '1 ;; [SELECT COUNT() FROM Opportunity WHERE CALENDAR_MONTH(CloseDate) = 2]');
        Assert.areEqual(2, [SELECT COUNT() FROM Opportunity WHERE CALENDAR_QUARTER(CloseDate) = 1], '2 ;; [SELECT COUNT() FROM Opportunity WHERE CALENDAR_QUARTER(CloseDate) = 1]');
    }
}
