@IsTest
private class ProbeAsyncJobStatus {
    @IsTest
    static void check() {
        Test.startTest();
        Id job = System.enqueueJob(new ProbeQ2());
        Test.stopTest();
        AsyncApexJob j = [SELECT Status, JobType FROM AsyncApexJob WHERE Id = :job];
        Assert.areEqual('Completed', j.Status, 'areEqual(\'Completed\', j.Status)');
        Assert.areEqual('Queueable', j.JobType, 'areEqual(\'Queueable\', j.JobType)');
    }
}
