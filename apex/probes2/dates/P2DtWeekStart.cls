@IsTest
private class P2DtWeekStart {
    @IsTest
    static void check() {
        Date d = Date.newInstance(2024, 6, 12);
        Integer diff = d.toStartOfWeek().daysBetween(d);
        Assert.isTrue(diff >= 0 && diff < 7, 'diff >= 0 && diff < 7');
    }
}
