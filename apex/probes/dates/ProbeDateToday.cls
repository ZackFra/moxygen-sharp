@IsTest
private class ProbeDateToday {
    @IsTest
    static void check() {
        Assert.areEqual(0, Date.today().daysBetween(Date.today()), 'areEqual(0, Date.today().daysBetween(Date.today()))');
    }
}
