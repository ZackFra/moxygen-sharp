@IsTest
private class P2DecCeilFloor {
    @IsTest
    static void check() {
        Assert.areEqual(-2, Decimal.valueOf('-2.9').setScale(0, RoundingMode.CEILING), '-2 ;; Decimal.valueOf(\'-2.9\').setScale(0, RoundingMode.CEILING)');
        Assert.areEqual(-3, Decimal.valueOf('-2.1').setScale(0, RoundingMode.FLOOR), '-3 ;; Decimal.valueOf(\'-2.1\').setScale(0, RoundingMode.FLOOR)');
    }
}
