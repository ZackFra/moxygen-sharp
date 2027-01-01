@IsTest
private class P2DtMonthsBetween {
    @IsTest
    static void check() {
        Assert.areEqual(1, Date.newInstance(2024, 1, 31).monthsBetween(Date.newInstance(2024, 2, 1)), '1 ;; Date.newInstance(2024, 1, 31).monthsBetween(Date.newInstance(2024, 2, 1))');
        Assert.areEqual(-14, Date.newInstance(2025, 3, 1).monthsBetween(Date.newInstance(2024, 1, 1)), '-14 ;; Date.newInstance(2025, 3, 1).monthsBetween(Date.newInstance(2024, 1, 1))');
    }
}
