@IsTest
private class P2StrUnicode {
    @IsTest
    static void check() {
        Assert.areEqual('A', '\u0041', '\'A\' ;; \'\\u0041\'');
        Assert.areEqual(233, 'é'.charAt(0), '233 ;; \'é\'.charAt(0)');
        Assert.areEqual(1, 'é'.codePointCount(0, 1), '1 ;; \'é\'.codePointCount(0, 1)');
    }
}
