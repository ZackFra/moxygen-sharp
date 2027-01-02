@IsTest
private class CoverageWide14MLegacyTest {
    @IsTest
    static void jdkFormat() {
        Datetime moment = Datetime.parse('10/14/2014 2:00 PM');
        Assert.areEqual(14, moment.hour());
        Assert.areEqual('10/14/2014 2:00 PM', moment.format());
        Assert.isTrue(moment.formatLong().startsWith('10/14/2014 2:00:00 PM '));
        String message;
        try { Datetime.parse('10/14/2014, 2:00 PM'); } catch (TypeException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid date/time: 10/14/2014, 2:00 PM', message);
    }
}
