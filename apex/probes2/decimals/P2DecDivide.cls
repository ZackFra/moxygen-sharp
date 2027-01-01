@IsTest
private class P2DecDivide {
    @IsTest
    static void check() {
        Decimal d = 10;
        Assert.areEqual(3.33, d.divide(3, 2, RoundingMode.HALF_UP), '3.33 ;; d.divide(3, 2, RoundingMode.HALF_UP)');
        Assert.areEqual(3.34, d.divide(3, 2, RoundingMode.UP), '3.34 ;; d.divide(3, 2, RoundingMode.UP)');
    }
}
