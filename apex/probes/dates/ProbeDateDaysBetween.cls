@IsTest
private class ProbeDateDaysBetween {
    @IsTest
    static void check() {
        Assert.areEqual(10, Date.newInstance(2024, 1, 1).daysBetween(Date.newInstance(2024, 1, 11)), 'areEqual(10, Date.newInstance(2024, 1, 1).daysBetween(Date.newInstance(2024, 1, 11)))');
        Assert.areEqual(-10, Date.newInstance(2024, 1, 11).daysBetween(Date.newInstance(2024, 1, 1)), 'areEqual(-10, Date.newInstance(2024, 1, 11).daysBetween(Date.newInstance(2024, 1, 1)))');
    }
}
