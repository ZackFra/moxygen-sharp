@IsTest
private class P2SoqlDayOnly {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        List<AggregateResult> r = [SELECT DAY_ONLY(CreatedDate) dd, COUNT(Id) n FROM Account GROUP BY DAY_ONLY(CreatedDate)];
        Assert.isTrue(r[0].get('dd') instanceof Date, 'r[0].get(\'dd\') instanceof Date');
    }
}
