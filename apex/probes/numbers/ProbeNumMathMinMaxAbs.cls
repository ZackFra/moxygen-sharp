@IsTest
private class ProbeNumMathMinMaxAbs {
    @IsTest
    static void check() {
        Assert.areEqual(3, Math.abs(-3), 'areEqual(3, Math.abs(-3))');
        Assert.areEqual(9, Math.max(4, 9), 'areEqual(9, Math.max(4, 9))');
        Assert.areEqual(4, Math.min(4, 9), 'areEqual(4, Math.min(4, 9))');
    }
}
