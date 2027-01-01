@IsTest
private class ProbeStrRepeatReverse {
    @IsTest
    static void check() {
        Assert.areEqual('ababab', 'ab'.repeat(3), 'areEqual(\'ababab\', \'ab\'.repeat(3))');
        Assert.areEqual('cba', 'abc'.reverse(), 'areEqual(\'cba\', \'abc\'.reverse())');
    }
}
