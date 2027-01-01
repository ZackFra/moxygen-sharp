@IsTest
private class ProbeNumDoubleValueOf {
    @IsTest
    static void check() {
        Double d = Double.valueOf('1.5');
        Assert.areEqual(3.0, d * 2, 'areEqual(3.0, d * 2)');
    }
}
