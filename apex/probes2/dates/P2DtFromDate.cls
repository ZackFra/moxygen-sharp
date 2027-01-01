@IsTest
private class P2DtFromDate {
    @IsTest
    static void check() {
        Date d = Date.newInstance(2024, 6, 1);
        Assert.areEqual(d, Datetime.newInstance(d, Time.newInstance(12, 0, 0, 0)).date(), 'd ;; Datetime.newInstance(d, Time.newInstance(12, 0, 0, 0)).date()');
        Assert.areEqual(d, Datetime.newInstanceGmt(d, Time.newInstance(12, 0, 0, 0)).dateGmt(), 'd ;; Datetime.newInstanceGmt(d, Time.newInstance(12, 0, 0, 0)).dateGmt()');
    }
}
