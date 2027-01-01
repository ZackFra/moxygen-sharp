@IsTest
private class ProbeDtEpoch {
    @IsTest
    static void check() {
        Datetime dt = Datetime.newInstanceGmt(1970, 1, 2, 0, 0, 0);
        Assert.areEqual(86400000L, dt.getTime(), 'areEqual(86400000L, dt.getTime())');
        Assert.areEqual(2, Datetime.newInstance(86400000L).dayGmt(), 'areEqual(2, Datetime.newInstance(86400000L).dayGmt())');
    }
}
