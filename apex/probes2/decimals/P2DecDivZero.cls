@IsTest
private class P2DecDivZero {
    @IsTest
    static void check() {
        Decimal d = 10;
        { Boolean thrownFlag = false; try { Decimal x = d / 0; } catch (MathException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected MathException: Decimal x = d / 0;'); }
    }
}
