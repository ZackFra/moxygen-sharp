@IsTest
private class P2DtTzInfo {
    @IsTest
    static void check() {
        TimeZone tz = TimeZone.getTimeZone('America/New_York');
        Assert.areEqual('America/New_York', tz.getID(), '\'America/New_York\' ;; tz.getID()');
        Assert.areEqual(-18000000, tz.getOffset(Datetime.newInstanceGmt(2024, 1, 15, 12, 0, 0)), '-18000000 ;; tz.getOffset(Datetime.newInstanceGmt(2024, 1, 15, 12, 0, 0))');
        Assert.areEqual(-14400000, tz.getOffset(Datetime.newInstanceGmt(2024, 7, 15, 12, 0, 0)), '-14400000 ;; tz.getOffset(Datetime.newInstanceGmt(2024, 7, 15, 12, 0, 0))');
    }
}
