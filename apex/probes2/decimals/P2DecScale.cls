@IsTest
private class P2DecScale {
    @IsTest
    static void check() {
        Assert.areEqual(3, Decimal.valueOf('1.230').scale(), '3 ;; Decimal.valueOf(\'1.230\').scale()');
        Assert.areEqual(2, Decimal.valueOf('1.230').stripTrailingZeros().scale(), '2 ;; Decimal.valueOf(\'1.230\').stripTrailingZeros().scale()');
        Assert.areEqual('1.50', String.valueOf(Decimal.valueOf('1.5').setScale(2)), '\'1.50\' ;; String.valueOf(Decimal.valueOf(\'1.5\').setScale(2))');
    }
}
