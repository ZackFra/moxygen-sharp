@IsTest
private class ProbeNumDecimalValueOf {
    @IsTest
    static void check() {
        Decimal d = Decimal.valueOf('12.50');
        Assert.isTrue(d == 12.5, 'isTrue(d == 12.5)');
    }
}
