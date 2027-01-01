@IsTest
private class P2TrgIsExecuting {
    @IsTest
    static void check() {
        Assert.isFalse(Trigger.isExecuting, 'Trigger.isExecuting');
        insert new Account(Name = 'x');
        Assert.isTrue(Trk.flag, 'Trk.flag');
        Assert.isFalse(Trigger.isExecuting, 'Trigger.isExecuting');
    }
}
