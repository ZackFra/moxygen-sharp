@IsTest
private class ProbeNumDecimalIntValue {
    @IsTest
    static void check() {
        Decimal d = 9.99;
        Assert.areEqual(9, d.intValue(), 'areEqual(9, d.intValue())');
    }
}
