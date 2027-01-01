@IsTest
private class ProbeNumDecimalAbs {
    @IsTest
    static void check() {
        Decimal d = -4.5;
        Assert.areEqual(4.5, d.abs(), 'areEqual(4.5, d.abs())');
    }
}
