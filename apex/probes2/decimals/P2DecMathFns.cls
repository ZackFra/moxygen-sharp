@IsTest
private class P2DecMathFns {
    @IsTest
    static void check() {
        Assert.areEqual(3.0, Math.ceil(2.1), '3.0 ;; Math.ceil(2.1)');
        Assert.areEqual(-3.0, Math.floor(-2.1), '-3.0 ;; Math.floor(-2.1)');
        Assert.areEqual(2L, Math.roundToLong(2.5), '2L ;; Math.roundToLong(2.5)');
        Assert.areEqual(1.0, Math.signum(42.0), '1.0 ;; Math.signum(42.0)');
    }
}
