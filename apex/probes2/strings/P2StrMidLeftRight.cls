@IsTest
private class P2StrMidLeftRight {
    @IsTest
    static void check() {
        Assert.areEqual('abc', 'abc'.left(10), '\'abc\' ;; \'abc\'.left(10)');
        Assert.areEqual('abc', 'abc'.right(10), '\'abc\' ;; \'abc\'.right(10)');
        Assert.areEqual('bc', 'abc'.mid(1, 10), '\'bc\' ;; \'abc\'.mid(1, 10)');
        Assert.areEqual('', 'abc'.mid(10, 2), '\'\' ;; \'abc\'.mid(10, 2)');
    }
}
