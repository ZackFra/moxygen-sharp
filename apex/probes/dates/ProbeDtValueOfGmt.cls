@IsTest
private class ProbeDtValueOfGmt {
    @IsTest
    static void check() {
        Datetime dt = Datetime.valueOfGmt('2024-06-05 13:45:30');
        Assert.areEqual(13, dt.hourGmt(), 'areEqual(13, dt.hourGmt())');
    }
}
