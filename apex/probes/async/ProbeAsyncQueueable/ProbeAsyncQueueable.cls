@IsTest
private class ProbeAsyncQueueable {
    @IsTest
    static void check() {
        Test.startTest();
        Id job = System.enqueueJob(new ProbeQ('queued'));
        Test.stopTest();
        Assert.isNotNull(job, 'isNotNull(job)');
        Account a = [SELECT Name FROM Account];
        Assert.areEqual('queued', a.Name, 'areEqual(\'queued\', a.Name)');
    }
}
