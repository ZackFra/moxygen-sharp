@IsTest
private class P2DecHalfEven {
    @IsTest
    static void check() {
        Assert.areEqual(2, Decimal.valueOf('2.5').setScale(0, RoundingMode.HALF_EVEN), '2 ;; Decimal.valueOf(\'2.5\').setScale(0, RoundingMode.HALF_EVEN)');
        Assert.areEqual(4, Decimal.valueOf('3.5').setScale(0, RoundingMode.HALF_EVEN), '4 ;; Decimal.valueOf(\'3.5\').setScale(0, RoundingMode.HALF_EVEN)');
    }
}
