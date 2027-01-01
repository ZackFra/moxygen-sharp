@IsTest
private class P2StrAbbrev {
    @IsTest
    static void check() {
        Assert.areEqual('a...', 'abcdefgh'.abbreviate(4), '\'a...\' ;; \'abcdefgh\'.abbreviate(4)');
    }
}
