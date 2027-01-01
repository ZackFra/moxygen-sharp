@IsTest
private class P2DecUnnecessary {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Decimal.valueOf('2.5').setScale(0, RoundingMode.UNNECESSARY); } catch (MathException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected MathException: Decimal.valueOf(\'2.5\').setScale(0, RoundingMode.UNNECESSARY);'); }
    }
}
