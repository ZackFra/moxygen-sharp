@IsTest
private class ProbeAsyncSchedulable {
    @IsTest
    static void check() {
        Test.startTest();
        String job = System.schedule('probe job', '0 0 0 1 1 ? 2099', new ProbeS());
        Test.stopTest();
        Assert.isNotNull(job, 'isNotNull(job)');
        Assert.areEqual(1, [SELECT COUNT() FROM Account], 'areEqual(1, [SELECT COUNT() FROM Account])');
    }
}
