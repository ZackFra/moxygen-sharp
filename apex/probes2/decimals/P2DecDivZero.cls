@IsTest
private class P2DecDivZero {
    @IsTest
    static void check() {
        Decimal d = 10;
        { Boolean thrown_ = false; try { Decimal x = d / 0; } catch (MathException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected MathException: Decimal x = d / 0;'); }
    }
}
