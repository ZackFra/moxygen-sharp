@IsTest
private class ProbeNumDecimalPrecision {
    @IsTest
    static void check() {
        Decimal a = 0.1;
        Decimal b = 0.2;
        Assert.isTrue(a + b == 0.3, 'isTrue(a + b == 0.3)');
    }
}
