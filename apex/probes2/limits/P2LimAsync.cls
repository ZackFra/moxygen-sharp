@IsTest
private class P2LimAsync {
    @IsTest
    static void check() {
        Assert.areEqual(50, Limits.getLimitQueueableJobs(), '50 ;; Limits.getLimitQueueableJobs()');
        Assert.areEqual(50, Limits.getLimitFutureCalls(), '50 ;; Limits.getLimitFutureCalls()');
        Assert.areEqual(300, Limits.getLimitAggregateQueries(), '300 ;; Limits.getLimitAggregateQueries()');
        Assert.areEqual(10, Limits.getLimitEmailInvocations(), '10 ;; Limits.getLimitEmailInvocations()');
    }
}
