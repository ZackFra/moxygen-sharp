@IsTest
private class P2DtTimeCmp {
    @IsTest
    static void check() {
        Assert.isTrue(Time.newInstance(1, 0, 0, 0) < Time.newInstance(1, 0, 0, 1), 'Time.newInstance(1, 0, 0, 0) < Time.newInstance(1, 0, 0, 1)');
        Assert.areEqual(Time.newInstance(0, 0, 1, 500), Time.newInstance(0, 0, 0, 500).addMilliseconds(1000), 'Time.newInstance(0, 0, 1, 500) ;; Time.newInstance(0, 0, 0, 500).addMilliseconds(1000)');
    }
}
