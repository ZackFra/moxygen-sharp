@IsTest
private class CoverageDoubleLiteralTest {
    static Double twice(Double value) {
        return value + value;
    }

    @IsTest
    static void assignsLiteralAndCallsDoubleMethod() {
        Double d = 3.6;
        Assert.areEqual(3, d.intValue(), 'Double.intValue truncates 3.6');
        Assert.areEqual(4, d.round(), 'Double.round rounds 3.6');
        Assert.areEqual(7.2, twice(3.6), 'Double method accepts a numeric literal');
        Decimal amount = 3.6;
        Assert.areEqual(3.6, amount.setScale(1), 'Decimal still accepts 3.6');
    }
}
