@IsTest
private class ProbeStrSubstring {
    @IsTest
    static void check() {
        String s = 'abcdef';
        Assert.areEqual('cde', s.substring(2, 5));
        Assert.areEqual('def', s.substring(3));
        Assert.areEqual('ab', s.left(2));
        Assert.areEqual('ef', s.right(2));
    }
}
