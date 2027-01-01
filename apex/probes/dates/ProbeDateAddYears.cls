@IsTest
private class ProbeDateAddYears {
    @IsTest
    static void check() {
        Assert.areEqual(Date.newInstance(2025, 2, 28), Date.newInstance(2024, 2, 29).addYears(1), 'areEqual(Date.newInstance(2025, 2, 28), Date.newInstance(2024, 2, 29).addYears(1))');
    }
}
