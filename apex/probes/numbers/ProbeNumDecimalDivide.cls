@IsTest
private class ProbeNumDecimalDivide {
    @IsTest
    static void check() {
        Decimal d = 10;
        Assert.areEqual(3.33, d.divide(3, 2), 'areEqual(3.33, d.divide(3, 2))');
    }
}
