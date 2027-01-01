@IsTest
private class P2DecExact {
    @IsTest
    static void check() {
        Assert.isTrue(0.1 + 0.2 == 0.3, '0.1 + 0.2 == 0.3');
        Decimal d = 0.1;
        d += 0.2;
        Assert.areEqual(0.3, d, '0.3 ;; d');
    }
}
