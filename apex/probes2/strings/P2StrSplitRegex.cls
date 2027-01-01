@IsTest
private class P2StrSplitRegex {
    @IsTest
    static void check() {
        Assert.areEqual(3, 'a1b22c'.split('\\d+').size(), '3 ;; \'a1b22c\'.split(\'\\\\d+\').size()');
        Assert.areEqual(2, 'a.b'.split('\\.').size(), '2 ;; \'a.b\'.split(\'\\\\.\').size()');
    }
}
