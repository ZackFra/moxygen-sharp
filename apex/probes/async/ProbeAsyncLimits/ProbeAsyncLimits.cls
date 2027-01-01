@IsTest
private class ProbeAsyncLimits {
    @IsTest
    static void check() {
        Test.startTest();
        System.enqueueJob(new ProbeQ3());
        Assert.areEqual(1, Limits.getQueueableJobs(), 'areEqual(1, Limits.getQueueableJobs())');
        Test.stopTest();
    }
}
