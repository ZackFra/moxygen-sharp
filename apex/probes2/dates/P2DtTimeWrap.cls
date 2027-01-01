@IsTest
private class P2DtTimeWrap {
    @IsTest
    static void check() {
        Assert.areEqual(Time.newInstance(1, 0, 0, 0), Time.newInstance(23, 0, 0, 0).addHours(2), 'Time.newInstance(1, 0, 0, 0) ;; Time.newInstance(23, 0, 0, 0).addHours(2)');
        Assert.areEqual(Time.newInstance(23, 59, 0, 0), Time.newInstance(0, 0, 0, 0).addMinutes(-1), 'Time.newInstance(23, 59, 0, 0) ;; Time.newInstance(0, 0, 0, 0).addMinutes(-1)');
    }
}
