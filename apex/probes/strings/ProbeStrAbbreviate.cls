@IsTest
private class ProbeStrAbbreviate {
    @IsTest
    static void check() {
        Assert.areEqual('abcd...', 'abcdefghij'.abbreviate(7), 'areEqual(\'abcd...\', \'abcdefghij\'.abbreviate(7))');
    }
}
