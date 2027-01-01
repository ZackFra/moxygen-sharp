@IsTest
private class P2StrPadCenter {
    @IsTest
    static void check() {
        Assert.areEqual('xyxyab', 'ab'.leftPad(6, 'xy'), '\'xyxyab\' ;; \'ab\'.leftPad(6, \'xy\')');
        Assert.areEqual('abxyxy', 'ab'.rightPad(6, 'xy'), '\'abxyxy\' ;; \'ab\'.rightPad(6, \'xy\')');
        Assert.areEqual(' ab  ', 'ab'.center(5), '\' ab  \' ;; \'ab\'.center(5)');
        Assert.areEqual('abc', 'abc'.leftPad(2), '\'abc\' ;; \'abc\'.leftPad(2)');
    }
}
