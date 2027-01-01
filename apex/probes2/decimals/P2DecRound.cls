@IsTest
private class P2DecRound {
    @IsTest
    static void check() {
        Assert.areEqual(3L, Decimal.valueOf('2.5').round(RoundingMode.HALF_UP), '3L ;; Decimal.valueOf(\'2.5\').round(RoundingMode.HALF_UP)');
        Assert.areEqual(2L, Decimal.valueOf('2.5').round(RoundingMode.HALF_EVEN), '2L ;; Decimal.valueOf(\'2.5\').round(RoundingMode.HALF_EVEN)');
    }
}
