@IsTest
private class P2AsyQueueState {
    @IsTest
    static void check() {
        Q q = new Q();
        q.items.add('a');
        Test.startTest();
        System.enqueueJob(q);
        Test.stopTest();
        Assert.areEqual('a', Trk.log()[0], '\'a\' ;; Trk.log()[0]');
    }
}
