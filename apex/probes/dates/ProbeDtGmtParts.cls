@IsTest
private class ProbeDtGmtParts {
    @IsTest
    static void check() {
        Datetime dt = Datetime.newInstanceGmt(2024, 6, 5, 13, 45, 30);
        Assert.areEqual(2024, dt.yearGmt(), 'areEqual(2024, dt.yearGmt())');
        Assert.areEqual(6, dt.monthGmt(), 'areEqual(6, dt.monthGmt())');
        Assert.areEqual(5, dt.dayGmt(), 'areEqual(5, dt.dayGmt())');
        Assert.areEqual(13, dt.hourGmt(), 'areEqual(13, dt.hourGmt())');
        Assert.areEqual(45, dt.minuteGmt(), 'areEqual(45, dt.minuteGmt())');
        Assert.areEqual(30, dt.secondGmt(), 'areEqual(30, dt.secondGmt())');
    }
}
