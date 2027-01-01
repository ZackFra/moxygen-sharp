@IsTest
private class P2DecShift {
    @IsTest
    static void check() {
        Assert.areEqual(-4, -8 >> 1, '-4 ;; -8 >> 1');
        Assert.areEqual(2147483647, -1 >>> 1, '2147483647 ;; -1 >>> 1');
        Assert.areEqual(-6, ~5, '-6 ;; ~5');
    }
}
