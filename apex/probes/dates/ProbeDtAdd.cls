@IsTest
private class ProbeDtAdd {
    @IsTest
    static void check() {
        Datetime dt = Datetime.newInstanceGmt(2024, 1, 1, 23, 0, 0);
        Assert.areEqual(2, dt.addHours(2).dayGmt(), 'areEqual(2, dt.addHours(2).dayGmt())');
        Assert.areEqual(30, dt.addMinutes(30).minuteGmt(), 'areEqual(30, dt.addMinutes(30).minuteGmt())');
        Assert.areEqual(15, dt.addSeconds(15).secondGmt(), 'areEqual(15, dt.addSeconds(15).secondGmt())');
        Assert.areEqual(2, dt.addMonths(1).monthGmt(), 'areEqual(2, dt.addMonths(1).monthGmt())');
    }
}
