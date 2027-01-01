@IsTest
private class P2DecUnnecessary {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Decimal.valueOf('2.5').setScale(0, RoundingMode.UNNECESSARY); } catch (MathException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected MathException: Decimal.valueOf(\'2.5\').setScale(0, RoundingMode.UNNECESSARY);'); }
    }
}
