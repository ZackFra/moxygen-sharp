@IsTest
private class P2JsonLongDec {
    @IsTest
    static void check() {
        Assert.areEqual(9000000000L, (Long) JSON.deserialize('9000000000', Long.class), '9000000000L ;; (Long) JSON.deserialize(\'9000000000\', Long.class)');
        Assert.areEqual(123.456, (Decimal) JSON.deserialize('123.456', Decimal.class), '123.456 ;; (Decimal) JSON.deserialize(\'123.456\', Decimal.class)');
    }
}
