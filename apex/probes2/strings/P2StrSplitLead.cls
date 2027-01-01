@IsTest
private class P2StrSplitLead {
    @IsTest
    static void check() {
        List<String> p = ',a,b'.split(',');
        Assert.areEqual(3, p.size(), '3 ;; p.size()');
        Assert.areEqual('', p[0], '\'\' ;; p[0]');
    }
}
