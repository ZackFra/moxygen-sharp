@IsTest
private class ProbeNumDecimalRounding {
    @IsTest
    static void check() {
        Decimal d = 2.5;
        Assert.areEqual(3, d.setScale(0, RoundingMode.HALF_UP).intValue(), 'areEqual(3, d.setScale(0, RoundingMode.HALF_UP).intValue())');
        Assert.areEqual(2, d.setScale(0, RoundingMode.HALF_EVEN).intValue(), 'areEqual(2, d.setScale(0, RoundingMode.HALF_EVEN).intValue())');
        Assert.areEqual(2, d.setScale(0, RoundingMode.DOWN).intValue(), 'areEqual(2, d.setScale(0, RoundingMode.DOWN).intValue())');
    }
}
