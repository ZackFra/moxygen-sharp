@IsTest
private class P2DecMixed {
    @IsTest
    static void check() {
        Integer i = 3;
        Decimal d = i;
        d = d * 1.5;
        Assert.areEqual(4.5, d, '4.5 ;; d');
    }
}
