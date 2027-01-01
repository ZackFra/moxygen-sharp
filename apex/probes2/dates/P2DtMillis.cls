@IsTest
private class P2DtMillis {
    @IsTest
    static void check() {
        Datetime d = Datetime.newInstance(1700000000123L);
        Assert.areEqual(123, d.millisecondGmt(), '123 ;; d.millisecondGmt()');
        Assert.areEqual(1700000000123L, d.getTime(), '1700000000123L ;; d.getTime()');
    }
}
