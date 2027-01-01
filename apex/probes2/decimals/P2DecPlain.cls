@IsTest
private class P2DecPlain {
    @IsTest
    static void check() {
        Assert.areEqual('1000', Decimal.valueOf('1E+3').toPlainString(), '\'1000\' ;; Decimal.valueOf(\'1E+3\').toPlainString()');
    }
}
