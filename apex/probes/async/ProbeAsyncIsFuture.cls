@IsTest
private class ProbeAsyncIsFuture {
    @IsTest
    static void check() {
        Assert.isFalse(System.isFuture(), 'isFalse(System.isFuture())');
        Assert.isFalse(System.isBatch(), 'isFalse(System.isBatch())');
        Assert.isFalse(System.isQueueable(), 'isFalse(System.isQueueable())');
    }
}
