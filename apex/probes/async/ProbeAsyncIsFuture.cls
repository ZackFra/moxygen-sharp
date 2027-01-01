@IsTest
private class ProbeAsyncIsFuture {
    @IsTest
    static void check() {
        Assert.isFalse(System.isFuture());
        Assert.isFalse(System.isBatch());
        Assert.isFalse(System.isQueueable());
    }
}
