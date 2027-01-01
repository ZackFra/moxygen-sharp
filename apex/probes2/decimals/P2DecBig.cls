@IsTest
private class P2DecBig {
    @IsTest
    static void check() {
        Decimal d = Decimal.valueOf('12345678901234567890.12');
        Assert.areEqual('12345678901234567890.13', String.valueOf(d + 0.01), '\'12345678901234567890.13\' ;; String.valueOf(d + 0.01)');
    }
}
