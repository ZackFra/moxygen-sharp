@IsTest
private class P2StrNormalize {
    @IsTest
    static void check() {
        Assert.areEqual('a b c', '  a   b\tc '.normalizeSpace(), '\'a b c\' ;; \'  a   b\\tc \'.normalizeSpace()');
    }
}
