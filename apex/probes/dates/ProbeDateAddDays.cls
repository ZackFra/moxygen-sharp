@IsTest
private class ProbeDateAddDays {
    @IsTest
    static void check() {
        Assert.areEqual(Date.newInstance(2024, 3, 1), Date.newInstance(2024, 2, 28).addDays(2), 'areEqual(Date.newInstance(2024, 3, 1), Date.newInstance(2024, 2, 28).addDays(2))');
        Assert.areEqual(Date.newInstance(2023, 12, 31), Date.newInstance(2024, 1, 1).addDays(-1), 'areEqual(Date.newInstance(2023, 12, 31), Date.newInstance(2024, 1, 1).addDays(-1))');
    }
}
