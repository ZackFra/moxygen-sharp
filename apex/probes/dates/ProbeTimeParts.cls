@IsTest
private class ProbeTimeParts {
    @IsTest
    static void check() {
        Time t = Time.newInstance(10, 20, 30, 400);
        Assert.areEqual(10, t.hour(), 'areEqual(10, t.hour())');
        Assert.areEqual(20, t.minute(), 'areEqual(20, t.minute())');
        Assert.areEqual(30, t.second(), 'areEqual(30, t.second())');
        Assert.areEqual(400, t.millisecond(), 'areEqual(400, t.millisecond())');
    }
}
