@IsTest
private class P2JsonExponent {
    @IsTest
    static void check() {
        Assert.areEqual(1500, (Decimal) JSON.deserialize('1.5e3', Decimal.class), '1500 ;; (Decimal) JSON.deserialize(\'1.5e3\', Decimal.class)');
    }
}
