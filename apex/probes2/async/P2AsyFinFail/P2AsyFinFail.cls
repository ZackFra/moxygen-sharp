@IsTest
private class P2AsyFinFail {
    @IsTest
    static void check() {
        Test.startTest();
        System.enqueueJob(new Q());
        try { Test.stopTest(); } catch (Exception e) { }
        Assert.areEqual('UNHANDLED_EXCEPTION:boom', Trk.log()[0], '\'UNHANDLED_EXCEPTION:boom\' ;; Trk.log()[0]');
    }
}
