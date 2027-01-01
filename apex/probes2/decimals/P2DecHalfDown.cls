@IsTest
private class P2DecHalfDown {
    @IsTest
    static void check() {
        Assert.areEqual(2, Decimal.valueOf('2.5').setScale(0, RoundingMode.HALF_DOWN), '2 ;; Decimal.valueOf(\'2.5\').setScale(0, RoundingMode.HALF_DOWN)');
        Assert.areEqual(3, Decimal.valueOf('2.51').setScale(0, RoundingMode.HALF_DOWN), '3 ;; Decimal.valueOf(\'2.51\').setScale(0, RoundingMode.HALF_DOWN)');
    }
}
