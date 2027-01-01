@IsTest
private class P2DecCompound {
    @IsTest
    static void check() {
        Decimal d = 10;
        d /= 4;
        d -= 0.5;
        d *= 3;
        Assert.areEqual(6, d, '6 ;; d');
    }
}
