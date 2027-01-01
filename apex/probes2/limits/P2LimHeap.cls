@IsTest
private class P2LimHeap {
    @IsTest
    static void check() {
        Assert.isTrue(Limits.getHeapSize() >= 0, 'Limits.getHeapSize() >= 0');
        Assert.isTrue(Limits.getLimitHeapSize() >= 6000000, 'Limits.getLimitHeapSize() >= 6000000');
        Assert.isTrue(Limits.getCpuTime() >= 0, 'Limits.getCpuTime() >= 0');
    }
}
