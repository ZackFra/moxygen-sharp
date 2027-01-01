@IsTest
private class P2DecUnnecessary {
    @IsTest
    static void check() {
        { Boolean wasThrown = false; try { Decimal.valueOf('2.5').setScale(0, RoundingMode.UNNECESSARY); } catch (MathException caughtEx) { wasThrown = true; } Assert.isTrue(wasThrown, 'expected MathException: Decimal.valueOf(\'2.5\').setScale(0, RoundingMode.UNNECESSARY);'); }
    }
}
