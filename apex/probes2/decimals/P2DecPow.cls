@IsTest
private class P2DecPow {
    @IsTest
    static void check() {
        Assert.areEqual(1.21, Decimal.valueOf('1.1').pow(2), '1.21 ;; Decimal.valueOf(\'1.1\').pow(2)');
    }
}
