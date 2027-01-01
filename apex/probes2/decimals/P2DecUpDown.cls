@IsTest
private class P2DecUpDown {
    @IsTest
    static void check() {
        Assert.areEqual(-3, Decimal.valueOf('-2.1').setScale(0, RoundingMode.UP), '-3 ;; Decimal.valueOf(\'-2.1\').setScale(0, RoundingMode.UP)');
        Assert.areEqual(-2, Decimal.valueOf('-2.9').setScale(0, RoundingMode.DOWN), '-2 ;; Decimal.valueOf(\'-2.9\').setScale(0, RoundingMode.DOWN)');
    }
}
