@IsTest
private class P2DecDivZero {
    @IsTest
    static void check() {
        Decimal d = 10;
        { Boolean wasThrown = false; try { Decimal x = d / 0; } catch (MathException caughtEx) { wasThrown = true; } Assert.isTrue(wasThrown, 'expected MathException: Decimal x = d / 0;'); }
    }
}
