@IsTest
private class P2SoqlDayFuncs {
    @IsTest
    static void check() {
        insert new List<Opportunity>{
            new Opportunity(Name = 'o1', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 1, 15), Amount = 10),
            new Opportunity(Name = 'o2', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 2, 20), Amount = 20),
            new Opportunity(Name = 'o3', StageName = 'Prospecting', CloseDate = Date.newInstance(2021, 5, 10), Amount = 30)
        };
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity WHERE DAY_IN_MONTH(CloseDate) = 15], '1 ;; [SELECT COUNT() FROM Opportunity WHERE DAY_IN_MONTH(CloseDate) = 15]');
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity WHERE DAY_IN_YEAR(CloseDate) = 51], '1 ;; [SELECT COUNT() FROM Opportunity WHERE DAY_IN_YEAR(CloseDate) = 51]');
        Assert.areEqual(1, [SELECT COUNT() FROM Opportunity WHERE DAY_IN_WEEK(CloseDate) = 4], '1 ;; [SELECT COUNT() FROM Opportunity WHERE DAY_IN_WEEK(CloseDate) = 4]');
    }
}
