@IsTest
private class ProbeDtFormatZone {
    @IsTest
    static void check() {
        Datetime dt = Datetime.newInstanceGmt(2024, 6, 5, 13, 0, 0);
        Assert.areEqual('09', dt.format('HH', 'America/New_York'), 'areEqual(\'09\', dt.format(\'HH\', \'America/New_York\'))');
    }
}
