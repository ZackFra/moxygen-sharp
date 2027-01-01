@IsTest
private class P2StrReplaceAll {
    @IsTest
    static void check() {
        Assert.areEqual('b-a', 'a-b'.replaceAll('(\\w)-(\\w)', '$2-$1'), '\'b-a\' ;; \'a-b\'.replaceAll(\'(\\\\w)-(\\\\w)\', \'$2-$1\')');
        Assert.areEqual('x-b', 'a-b'.replaceFirst('a', 'x'), '\'x-b\' ;; \'a-b\'.replaceFirst(\'a\', \'x\')');
    }
}
