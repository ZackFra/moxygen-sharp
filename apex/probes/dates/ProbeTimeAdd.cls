@IsTest
private class ProbeTimeAdd {
    @IsTest
    static void check() {
        Time t = Time.newInstance(23, 50, 0, 0);
        Assert.areEqual(0, t.addMinutes(20).hour(), 'areEqual(0, t.addMinutes(20).hour())');
        Assert.areEqual(10, t.addMinutes(20).minute(), 'areEqual(10, t.addMinutes(20).minute())');
    }
}
