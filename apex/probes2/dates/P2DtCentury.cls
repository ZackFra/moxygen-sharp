@IsTest
private class P2DtCentury {
    @IsTest
    static void check() {
        Assert.isFalse(Date.isLeapYear(1900), 'Date.isLeapYear(1900)');
        Assert.isTrue(Date.isLeapYear(2000), 'Date.isLeapYear(2000)');
        Assert.areEqual(29, Date.daysInMonth(2000, 2), '29 ;; Date.daysInMonth(2000, 2)');
        Assert.areEqual(366, Date.newInstance(2024, 12, 31).dayOfYear(), '366 ;; Date.newInstance(2024, 12, 31).dayOfYear()');
    }
}
