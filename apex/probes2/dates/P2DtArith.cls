@IsTest
private class P2DtArith {
    @IsTest
    static void check() {
        Date d = Date.newInstance(2024, 3, 1);
        Assert.areEqual(Date.newInstance(2024, 2, 29), d - 1, 'Date.newInstance(2024, 2, 29) ;; d - 1');
        Assert.areEqual(Date.newInstance(2024, 3, 11), d + 10, 'Date.newInstance(2024, 3, 11) ;; d + 10');
        Assert.areEqual(10, d.daysBetween(d + 10), '10 ;; d.daysBetween(d + 10)');
    }
}
