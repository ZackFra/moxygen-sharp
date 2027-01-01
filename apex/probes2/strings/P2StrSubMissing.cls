@IsTest
private class P2StrSubMissing {
    @IsTest
    static void check() {
        Assert.areEqual('abc', 'abc'.substringBefore('z'), '\'abc\' ;; \'abc\'.substringBefore(\'z\')');
        Assert.areEqual('', 'abc'.substringAfter('z'), '\'\' ;; \'abc\'.substringAfter(\'z\')');
        Assert.areEqual('a.b', 'a.b.c'.substringBeforeLast('.'), '\'a.b\' ;; \'a.b.c\'.substringBeforeLast(\'.\')');
        Assert.areEqual('c', 'a.b.c'.substringAfterLast('.'), '\'c\' ;; \'a.b.c\'.substringAfterLast(\'.\')');
    }
}
