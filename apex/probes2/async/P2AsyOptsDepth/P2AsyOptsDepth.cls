@IsTest
private class P2AsyOptsDepth {
    @IsTest
    static void check() {
        AsyncOptions o = new AsyncOptions();
        o.MaximumQueueableStackDepth = 3;
        Test.startTest();
        System.enqueueJob(new Q(), o);
        Test.stopTest();
        Assert.areEqual('3:1:true', Trk.log()[0], '\'3:1:true\' ;; Trk.log()[0]');
    }
}
