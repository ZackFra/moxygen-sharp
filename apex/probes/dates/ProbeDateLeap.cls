@IsTest
private class ProbeDateLeap {
    @IsTest
    static void check() {
        Assert.isTrue(Date.isLeapYear(2000), 'isTrue(Date.isLeapYear(2000))');
        Assert.isFalse(Date.isLeapYear(1900), 'isFalse(Date.isLeapYear(1900))');
        Assert.areEqual(29, Date.daysInMonth(2024, 2), 'areEqual(29, Date.daysInMonth(2024, 2))');
    }
}
