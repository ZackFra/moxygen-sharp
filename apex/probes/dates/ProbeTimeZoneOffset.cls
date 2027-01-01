@IsTest
private class ProbeTimeZoneOffset {
    @IsTest
    static void check() {
        TimeZone tz = TimeZone.getTimeZone('America/New_York');
        Assert.areEqual(-18000000, tz.getOffset(Datetime.newInstanceGmt(2024, 1, 15)), 'areEqual(-18000000, tz.getOffset(Datetime.newInstanceGmt(2024, 1, 15)))');
    }
}
