@IsTest
private class ProbeDateCompare {
    @IsTest
    static void check() {
        Date a = Date.newInstance(2024, 1, 1);
        Date b = Date.newInstance(2024, 1, 2);
        Assert.isTrue(a < b);
        Assert.isTrue(b >= a);
        Assert.isTrue(a.isSameDay(Date.newInstance(2024, 1, 1)));
    }
}
