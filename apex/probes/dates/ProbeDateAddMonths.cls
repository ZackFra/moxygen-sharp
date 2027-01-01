@IsTest
private class ProbeDateAddMonths {
    @IsTest
    static void check() {
        Assert.areEqual(Date.newInstance(2023, 2, 28), Date.newInstance(2023, 1, 31).addMonths(1), 'areEqual(Date.newInstance(2023, 2, 28), Date.newInstance(2023, 1, 31).addMonths(1))');
    }
}
