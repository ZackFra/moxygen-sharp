@IsTest
private class P2StrSwap {
    @IsTest
    static void check() {
        Assert.areEqual('aB', 'Ab'.swapCase(), '\'aB\' ;; \'Ab\'.swapCase()');
        Assert.areEqual('abc', 'Abc'.uncapitalize(), '\'abc\' ;; \'Abc\'.uncapitalize()');
    }
}
