@IsTest
private class P2StrSplitNone {
    @IsTest
    static void check() {
        Assert.areEqual(1, 'abc'.split(',').size(), '1 ;; \'abc\'.split(\',\').size()');
    }
}
