@IsTest
private class ProbeStrRepeatReverse {
    @IsTest
    static void check() {
        Assert.areEqual('ababab', 'ab'.repeat(3));
        Assert.areEqual('cba', 'abc'.reverse());
    }
}
