@IsTest
private class ProbeAsyncQueueable {
    @IsTest
    static void check() {
        Test.startTest();
        Id job = System.enqueueJob(new ProbeQ('queued'));
        Test.stopTest();
        Assert.isNotNull(job);
        Assert.areEqual('queued', [SELECT Name FROM Account].Name);
    }
}
