@IsTest
private class P2DecLongMath {
    @IsTest
    static void check() {
        Long l = 2147483647;
        l += 1;
        Assert.areEqual(2147483648L, l, '2147483648L ;; l');
    }
}
