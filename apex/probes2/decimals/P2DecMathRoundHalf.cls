@IsTest
private class P2DecMathRoundHalf {
    @IsTest
    static void check() {
        Assert.areEqual(3, Math.round(2.5), '3 ;; Math.round(2.5)');
        Assert.areEqual(2, Math.round(2.4), '2 ;; Math.round(2.4)');
    }
}
