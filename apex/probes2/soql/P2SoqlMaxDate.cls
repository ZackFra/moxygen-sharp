@IsTest
private class P2SoqlMaxDate {
    @IsTest
    static void check() {
        insert new List<Opportunity>{
            new Opportunity(Name = 'o1', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 1, 15), Amount = 10),
            new Opportunity(Name = 'o2', StageName = 'Prospecting', CloseDate = Date.newInstance(2020, 2, 20), Amount = 20),
            new Opportunity(Name = 'o3', StageName = 'Prospecting', CloseDate = Date.newInstance(2021, 5, 10), Amount = 30)
        };
        AggregateResult r = [SELECT MAX(CloseDate) m FROM Opportunity];
        Assert.areEqual(Date.newInstance(2021, 5, 10), (Date) r.get('m'), 'Date.newInstance(2021, 5, 10) ;; (Date) r.get(\'m\')');
    }
}
