@IsTest
private class P2DecScaleEq {
    @IsTest
    static void check() {
        Assert.isTrue(1.0 == 1.00, '1.0 == 1.00');
    }
}
