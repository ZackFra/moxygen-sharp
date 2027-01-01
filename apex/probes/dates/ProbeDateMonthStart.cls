@IsTest
private class ProbeDateMonthStart {
    @IsTest
    static void check() {
        Assert.areEqual(Date.newInstance(2024, 5, 1), Date.newInstance(2024, 5, 17).toStartOfMonth(), 'areEqual(Date.newInstance(2024, 5, 1), Date.newInstance(2024, 5, 17).toStartOfMonth())');
    }
}
