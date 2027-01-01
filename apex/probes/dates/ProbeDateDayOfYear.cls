@IsTest
private class ProbeDateDayOfYear {
    @IsTest
    static void check() {
        Assert.areEqual(61, Date.newInstance(2024, 3, 1).dayOfYear(), 'areEqual(61, Date.newInstance(2024, 3, 1).dayOfYear())');
    }
}
