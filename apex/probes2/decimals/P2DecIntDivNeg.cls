@IsTest
private class P2DecIntDivNeg {
    @IsTest
    static void check() {
        Assert.areEqual(-3, -7 / 2, '-3 ;; -7 / 2');
        Assert.areEqual(-1, Math.mod(-7, 2), '-1 ;; Math.mod(-7, 2)');
    }
}
