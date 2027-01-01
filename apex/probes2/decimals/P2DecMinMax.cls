@IsTest
private class P2DecMinMax {
    @IsTest
    static void check() {
        Assert.areEqual(1.5, Math.min(1.5, 2.5), '1.5 ;; Math.min(1.5, 2.5)');
        Assert.areEqual(2.5, Math.max(1.5, 2.5), '2.5 ;; Math.max(1.5, 2.5)');
    }
}
