@IsTest
private class P2DtPreEpoch {
    @IsTest
    static void check() {
        Datetime d = Datetime.newInstance(-1000L);
        Assert.areEqual(1969, d.yearGmt(), '1969 ;; d.yearGmt()');
        Assert.areEqual(59, d.secondGmt(), '59 ;; d.secondGmt()');
    }
}
