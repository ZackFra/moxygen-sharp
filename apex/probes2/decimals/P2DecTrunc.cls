@IsTest
private class P2DecTrunc {
    @IsTest
    static void check() {
        Assert.areEqual(-2, Decimal.valueOf('-2.9').intValue(), '-2 ;; Decimal.valueOf(\'-2.9\').intValue()');
        Assert.areEqual(5000000000L, Decimal.valueOf('5000000000.7').longValue(), '5000000000L ;; Decimal.valueOf(\'5000000000.7\').longValue()');
    }
}
