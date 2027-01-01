@IsTest
private class ProbeStrDeleteWhitespace {
    @IsTest
    static void check() {
        Assert.areEqual('abc', ' a b\tc '.deleteWhitespace(), 'areEqual(\'abc\', \' a b\\tc \'.deleteWhitespace())');
    }
}
