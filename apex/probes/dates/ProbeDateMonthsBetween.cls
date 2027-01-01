@IsTest
private class ProbeDateMonthsBetween {
    @IsTest
    static void check() {
        Assert.areEqual(14, Date.newInstance(2023, 1, 15).monthsBetween(Date.newInstance(2024, 3, 1)), 'areEqual(14, Date.newInstance(2023, 1, 15).monthsBetween(Date.newInstance(2024, 3, 1)))');
    }
}
