@IsTest
private class P2StrRemove {
    @IsTest
    static void check() {
        Assert.areEqual('bc', 'abc'.removeStart('a'), '\'bc\' ;; \'abc\'.removeStart(\'a\')');
        Assert.areEqual('ab', 'abc'.removeEndIgnoreCase('C'), '\'ab\' ;; \'abc\'.removeEndIgnoreCase(\'C\')');
        Assert.areEqual('a c', 'abc'.overlay(' ', 1, 2), '\'a c\' ;; \'abc\'.overlay(\' \', 1, 2)');
    }
}
