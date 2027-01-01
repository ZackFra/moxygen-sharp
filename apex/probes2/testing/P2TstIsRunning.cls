@IsTest
private class P2TstIsRunning {
    @IsTest
    static void check() {
        Assert.isTrue(Test.isRunningTest(), 'Test.isRunningTest()');
        Assert.isFalse(System.isBatch(), 'System.isBatch()');
        Assert.isFalse(System.isQueueable(), 'System.isQueueable()');
        Assert.isFalse(System.isScheduled(), 'System.isScheduled()');
        Assert.isFalse(System.isFuture(), 'System.isFuture()');
    }
}
