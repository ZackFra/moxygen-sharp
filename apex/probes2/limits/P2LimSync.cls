@IsTest
private class P2LimSync {
    @IsTest
    static void check() {
        Assert.areEqual(100, Limits.getLimitQueries(), '100 ;; Limits.getLimitQueries()');
        Assert.areEqual(50000, Limits.getLimitQueryRows(), '50000 ;; Limits.getLimitQueryRows()');
        Assert.areEqual(150, Limits.getLimitDmlStatements(), '150 ;; Limits.getLimitDmlStatements()');
        Assert.areEqual(10000, Limits.getLimitDmlRows(), '10000 ;; Limits.getLimitDmlRows()');
        Assert.areEqual(100, Limits.getLimitCallouts(), '100 ;; Limits.getLimitCallouts()');
        Assert.areEqual(10000, Limits.getLimitCpuTime(), '10000 ;; Limits.getLimitCpuTime()');
    }
}
