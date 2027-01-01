@IsTest
private class ProbeNumMathPowSqrt {
    @IsTest
    static void check() {
        Assert.areEqual(8.0, Math.pow(2, 3), 'areEqual(8.0, Math.pow(2, 3))');
        Assert.areEqual(4.0, Math.sqrt(16), 'areEqual(4.0, Math.sqrt(16))');
    }
}
