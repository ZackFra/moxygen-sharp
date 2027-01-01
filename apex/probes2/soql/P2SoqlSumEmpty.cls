@IsTest
private class P2SoqlSumEmpty {
    @IsTest
    static void check() {
        AggregateResult r = [SELECT SUM(NumberOfEmployees) s, COUNT(Id) n FROM Account];
        Assert.isNull(r.get('s'), 'r.get(\'s\')');
        Assert.areEqual(0, r.get('n'), '0 ;; r.get(\'n\')');
    }
}
