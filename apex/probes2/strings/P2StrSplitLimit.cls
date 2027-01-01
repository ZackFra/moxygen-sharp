@IsTest
private class P2StrSplitLimit {
    @IsTest
    static void check() {
        Assert.areEqual(2, 'a,b,c'.split(',', 2).size(), '2 ;; \'a,b,c\'.split(\',\', 2).size()');
        Assert.areEqual('b,c', 'a,b,c'.split(',', 2)[1], '\'b,c\' ;; \'a,b,c\'.split(\',\', 2)[1]');
        Assert.areEqual(3, 'a,b,'.split(',', -1).size(), '3 ;; \'a,b,\'.split(\',\', -1).size()');
    }
}
