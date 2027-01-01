@IsTest
private class P2AsyOptsDelay {
    @IsTest
    static void check() {
        AsyncOptions o = new AsyncOptions();
        o.MinimumQueueableDelayInMinutes = 5;
        Test.startTest();
        System.enqueueJob(new Q(), o);
        Test.stopTest();
        Assert.areEqual('5:false', Trk.log()[0], '\'5:false\' ;; Trk.log()[0]');
    }
}
