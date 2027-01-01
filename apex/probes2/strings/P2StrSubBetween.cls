@IsTest
private class P2StrSubBetween {
    @IsTest
    static void check() {
        Assert.areEqual('b', 'a[b]c[d]'.substringBetween('[', ']'), '\'b\' ;; \'a[b]c[d]\'.substringBetween(\'[\', \']\')');
        Assert.isNull('abc'.substringBetween('[', ']'), '\'abc\'.substringBetween(\'[\', \']\')');
    }
}
