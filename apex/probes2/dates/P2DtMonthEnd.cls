@IsTest
private class P2DtMonthEnd {
    @IsTest
    static void check() {
        Assert.areEqual(Date.newInstance(2023, 2, 28), Date.newInstance(2023, 1, 31).addMonths(1), 'Date.newInstance(2023, 2, 28) ;; Date.newInstance(2023, 1, 31).addMonths(1)');
        Assert.areEqual(Date.newInstance(2024, 2, 29), Date.newInstance(2024, 3, 31).addMonths(-1), 'Date.newInstance(2024, 2, 29) ;; Date.newInstance(2024, 3, 31).addMonths(-1)');
    }
}
